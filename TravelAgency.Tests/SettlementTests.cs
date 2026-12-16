using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TravelAgency.Core;
using TravelAgency.Logic.Auth;
using TravelAgency.Logic.Request;
using TravelAgency.Logic.Settlements;
using TravelAgency.Tests.Infrastructure;

namespace TravelAgency.Tests;

// Commissions and settlements (#16): every sale and refund moves the balance of its agency; a settlement
// pays the agency (a transfer to its verified payout account) or charges it (with Stripe, blocking it when
// it is not paid in time).
[Collection(nameof(ApiCollection))]
public class SettlementTests
{
    private readonly ApiFactory _factory;
    private readonly Scenario _scenario;

    public SettlementTests(ApiFactory factory)
    {
        _factory = factory;
        _scenario = new Scenario(factory);
    }

    private async Task<(decimal Online, decimal Counter)> Rates()
    {
        var value = await Scenario.Value(await _scenario.Client().GetAsync("Settings/commission-rates"));
        return (value.GetProperty("online").GetDecimal(), value.GetProperty("counter").GetDecimal());
    }

    private async Task<Guid> OnlineSale(Session agency, decimal price)
    {
        var offer = await _scenario.HotelOffer(agency, price: price);
        var tourist = await _scenario.Tourist();
        var created = await _scenario.ReserveOffer(tourist, offer);
        (await _scenario.PayReserve(tourist, created)).EnsureSuccessStatusCode();
        return (await Scenario.Value(created)).GetProperty("id").GetGuid();
    }

    private async Task<Guid> CounterSale(Session agency, decimal price)
    {
        var offer = await _scenario.HotelOffer(agency, price: price);
        var response = await _scenario.Client(agency).PostAsJsonAsync("ReserveTicket", new ReserveTicketRequest
        {
            Id = offer, IsSingleOffer = true, UserIdentity = Scenario.Identity(), UserIdentities = [Scenario.Identity()]
        });
        response.EnsureSuccessStatusCode();
        return (await Scenario.Value(response)).GetProperty("id").GetGuid();
    }

    private Task<HttpResponseMessage> SetAccount(Session admin, string holder = "Agency S.A.", string password = "password") =>
        _scenario.Client(admin).PutAsJsonAsync("Agency/me/payout-account", new PayoutAccountRequest
        {
            Holder = holder, Bank = "Banco Metropolitano", AccountNumber = "0598 1234 5678 9012", Currency = "USD",
            Password = password
        });

    private async Task<System.Text.Json.JsonElement> Settle(Guid agencyId)
    {
        var response = await _scenario.Client(await _scenario.AppEmployee()).PostAsync($"AdminAgency/{agencyId}/settlements", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await Scenario.Value(response);
    }

    private Task Forget(Guid agencyId) => _factory.WithContext(_ =>
    {
        using var scope = _factory.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<AccountStatus>().ForgetAgency(agencyId);
        return Task.CompletedTask;
    });

    [Fact]
    public async Task An_online_sale_owes_the_agency_its_price_minus_the_commission()
    {
        var (online, _) = await Rates();
        var agency = await _scenario.Agency();

        var reserve = await OnlineSale(agency, 33.33m);

        var entries = await Scenario.Value(await _scenario.Client(agency).GetAsync($"Ledger?$filter=reserveId eq {reserve}"));
        Assert.Equal(1, entries.GetArrayLength());
        var entry = entries[0];
        Assert.Equal(LedgerEntryTypes.OnlineSale, entry.GetProperty("type").GetString());
        Assert.Equal(online, entry.GetProperty("commissionRate").GetDecimal());
        Assert.Equal(Money.Round(33.33m * online / 100), entry.GetProperty("commission").GetDecimal());
        Assert.Equal(33.33m, entry.GetProperty("commission").GetDecimal() + entry.GetProperty("net").GetDecimal());
    }

    [Fact]
    public async Task A_counter_sale_owes_the_platform_the_lower_commission()
    {
        var (online, counter) = await Rates();
        var agency = await _scenario.Agency();

        var reserve = await CounterSale(agency, 200);

        var entry = (await Scenario.Value(await _scenario.Client(agency).GetAsync($"Ledger?$filter=reserveId eq {reserve}")))[0];
        Assert.Equal(LedgerEntryTypes.CounterSale, entry.GetProperty("type").GetString());
        Assert.True(counter < online);
        Assert.Equal(-Money.Round(200 * counter / 100), entry.GetProperty("net").GetDecimal());
    }

    [Fact]
    public async Task A_refund_gives_back_the_commission_of_the_part_refunded()
    {
        var (online, _) = await Rates();
        var agency = await _scenario.Agency();
        var reserve = await OnlineSale(agency, 100);

        (await _scenario.Client(agency).PostAsJsonAsync($"ReserveTourist/{reserve}/cancel", new CancelReserveRequest { Amount = 50 }))
            .EnsureSuccessStatusCode();

        var entries = await Scenario.Value(await _scenario.Client(agency)
            .GetAsync($"Ledger?$filter=reserveId eq {reserve}&$orderby=createdAt"));
        Assert.Equal(2, entries.GetArrayLength());
        var refund = entries[1];
        Assert.Equal(LedgerEntryTypes.Refund, refund.GetProperty("type").GetString());
        Assert.Equal(-Money.Round(50 * online / 100), refund.GetProperty("commission").GetDecimal());
        Assert.Equal(-(50 - Money.Round(50 * online / 100)), refund.GetProperty("net").GetDecimal());
        var balance = await Scenario.Value(await _scenario.Client(agency).GetAsync("Agency/me/balance"));
        Assert.Equal(50 - Money.Round(50 * online / 100), balance.GetProperty("balances")[0].GetProperty("unsettled").GetDecimal());
    }

    [Fact]
    public async Task A_positive_balance_is_paid_by_transfer_to_the_verified_account()
    {
        var agency = await _scenario.Agency();
        await OnlineSale(agency, 100);
        Assert.Equal(HttpStatusCode.NoContent, (await _scenario.Client(agency).PostAsync("Agency/me/settlements/request", null)).StatusCode);
        Assert.NotEqual(System.Text.Json.JsonValueKind.Null,
            (await Scenario.Value(await _scenario.Client(agency).GetAsync("Agency/me/balance"))).GetProperty("settlementRequestedAt").ValueKind);

        var settled = await Settle(agency.AgencyId!.Value);

        var settlement = settled[0];
        Assert.Equal(SettlementStatus.PayoutPending, settlement.GetProperty("status").GetString());
        Assert.True(settlement.GetProperty("amount").GetDecimal() > 0);
        Assert.True(settlement.GetProperty("missingPayoutAccount").GetBoolean());
        var id = settlement.GetProperty("id").GetGuid();
        var admin = await _scenario.AppEmployee();
        var withoutAccount = await _scenario.Client(admin).PostAsJsonAsync($"Settlement/{id}/paid", new SettlementPaidRequest { Reference = "TR-1" });
        Assert.Equal(HttpStatusCode.BadRequest, withoutAccount.StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await SetAccount(agency)).StatusCode);
        var paid = await _scenario.Client(admin).PostAsJsonAsync($"Settlement/{id}/paid", new SettlementPaidRequest { Reference = "TR-1" });

        Assert.Equal(HttpStatusCode.OK, paid.StatusCode);
        var value = await Scenario.Value(paid);
        Assert.Equal(SettlementStatus.Paid, value.GetProperty("status").GetString());
        Assert.Equal("059812345678 9012".Replace(" ", ""), value.GetProperty("payoutAccountNumber").GetString());
        var balance = await Scenario.Value(await _scenario.Client(agency).GetAsync("Agency/me/balance"));
        // nothing left to settle or to pay
        Assert.Equal(0, balance.GetProperty("balances").GetArrayLength());
        Assert.Equal(System.Text.Json.JsonValueKind.Null, balance.GetProperty("settlementRequestedAt").ValueKind);
        Assert.Equal(HttpStatusCode.Conflict,
            (await _scenario.Client(admin).PostAsJsonAsync($"Settlement/{id}/paid", new SettlementPaidRequest { Reference = "TR-2" })).StatusCode);
    }

    [Fact]
    public async Task A_negative_balance_is_charged_and_blocks_the_agency_when_overdue()
    {
        var agency = await _scenario.Agency();
        await CounterSale(agency, 100);
        var settlement = (await Settle(agency.AgencyId!.Value))[0];
        Assert.Equal(SettlementStatus.ChargePending, settlement.GetProperty("status").GetString());
        var id = settlement.GetProperty("id").GetGuid();

        // not paid in time
        await _factory.WithContext(async c =>
        {
            var s = await c.Settlements.FindAsync(id);
            s!.DueAt = DateTimeOffset.UtcNow.AddDays(-1);
            await c.SaveChangesAsync();
        });
        await Forget(agency.AgencyId.Value);
        var blocked = await _scenario.Client(agency).PostAsJsonAsync("ReserveTicket", new ReserveTicketRequest
        {
            Id = Guid.NewGuid(), IsSingleOffer = true, UserIdentity = Scenario.Identity(), UserIdentities = [Scenario.Identity()]
        });
        Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
        Assert.Equal(Messages.SettlementOverdue, (await Scenario.Value(blocked)).GetProperty("detail").GetString());
        Assert.True((await Scenario.Value(await _scenario.Client(agency).GetAsync("Agency/me/balance"))).GetProperty("overdue").GetBoolean());

        var payment = await _scenario.Client(agency).PostAsync($"Agency/me/settlements/{id}/payment", null);
        Assert.Equal(HttpStatusCode.OK, payment.StatusCode);
        Assert.Equal(-settlement.GetProperty("amount").GetDecimal(), (await Scenario.Value(payment)).GetProperty("amount").GetDecimal());
        var providerId = await _factory.WithContext(c => c.Settlements.Where(s => s.Id == id).Select(s => s.ProviderPaymentId).FirstAsync());
        _scenario.Payments.Succeed(providerId!);
        var confirmed = await _scenario.Client(agency).PostAsync($"Agency/me/settlements/{id}/confirm", null);

        Assert.Equal(HttpStatusCode.OK, confirmed.StatusCode);
        Assert.Equal(SettlementStatus.Paid, (await Scenario.Value(confirmed)).GetProperty("status").GetString());
        Assert.NotEqual(HttpStatusCode.Forbidden, (await _scenario.Client(agency).PostAsJsonAsync("ReserveTicket", new ReserveTicketRequest
        {
            Id = Guid.NewGuid(), IsSingleOffer = true, UserIdentity = Scenario.Identity(), UserIdentities = [Scenario.Identity()]
        })).StatusCode);
    }

    [Fact]
    public async Task The_movements_of_a_month_that_ended_are_settled_once()
    {
        var agency = await _scenario.Agency();
        var reserve = await OnlineSale(agency, 80);
        await _factory.WithContext(async c =>
        {
            foreach (var e in await c.LedgerEntries.Where(e => e.ReserveId == reserve).ToListAsync())
                e.CreatedAt = DateTimeOffset.UtcNow.AddMonths(-1).AddDays(-1);
            await c.SaveChangesAsync();
        });

        await _factory.WithContext(async _ =>
        {
            using var scope = _factory.Services.CreateScope();
            var service = scope.ServiceProvider.GetRequiredService<ISettlementService>();
            await service.SettleDue(DateTimeOffset.UtcNow);
            await service.SettleDue(DateTimeOffset.UtcNow);
        });

        var settlements = await Scenario.Value(await _scenario.Client(agency).GetAsync("Settlement"));
        Assert.Equal(1, settlements.GetArrayLength());
        Assert.Equal(SettlementStatus.PayoutPending, settlements[0].GetProperty("status").GetString());
    }

    [Fact]
    public async Task The_payout_account_needs_the_password_and_another_holder_waits_for_the_app()
    {
        var agency = await _scenario.Agency();

        Assert.Equal(HttpStatusCode.BadRequest, (await SetAccount(agency, password: "wrong")).StatusCode);
        var other = await Scenario.Value(await SetAccount(agency, holder: "Juan Pérez"));
        Assert.False(other.GetProperty("verified").GetBoolean());
        var manager = await _scenario.AgencyUser(agency, Roles.ManagerAgency);
        Assert.Equal(HttpStatusCode.Forbidden, (await SetAccount(manager)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await _scenario.Client(await _scenario.AppEmployee()).PostAsync($"AdminAgency/{agency.AgencyId}/payout-account/verify", null)).StatusCode);

        var verified = await _scenario.Client(await _scenario.AppAdmin()).PostAsync($"AdminAgency/{agency.AgencyId}/payout-account/verify", null);

        Assert.True((await Scenario.Value(verified)).GetProperty("verified").GetBoolean());
        var sameHolder = await Scenario.Value(await SetAccount(agency, holder: " agency s.a. "));
        Assert.True(sameHolder.GetProperty("verified").GetBoolean());
        var audit = await Scenario.Value(await _scenario.Client(await _scenario.AppAdmin())
            .GetAsync($"AdminAudit?$filter=targetId eq {agency.AgencyId} and action eq '{AuditActions.PayoutAccountChanged}'"));
        Assert.DoesNotContain("123456789012", audit.GetRawText());
    }

    [Fact]
    public async Task The_app_sees_and_filters_the_payout_accounts_and_the_requests_of_the_agencies()
    {
        var agency = await _scenario.Agency();
        var employee = await _scenario.AppEmployee();
        string State(System.Text.Json.JsonElement a) => a.GetProperty("payoutAccount").GetString()!;
        async Task<System.Text.Json.JsonElement> Read() =>
            await Scenario.Value(await _scenario.Client(employee).GetAsync($"AdminAgency/{agency.AgencyId}"));

        Assert.Equal(PayoutAccountStatus.None, State(await Read()));
        await SetAccount(agency, holder: "Otra Persona");
        await _scenario.Client(agency).PostAsync("Agency/me/settlements/request", null);

        var value = await Read();
        Assert.Equal(PayoutAccountStatus.Unverified, State(value));
        Assert.NotEqual(System.Text.Json.JsonValueKind.Null, value.GetProperty("settlementRequestedAt").ValueKind);
        var filtered = await Scenario.Value(await _scenario.Client(employee).GetAsync(
            $"AdminAgency?$filter=payoutAccount eq 'Unverified' and settlementRequestedAt ne null and id eq {agency.AgencyId}"));
        Assert.Equal(1, filtered.GetArrayLength());

        await _scenario.Client(await _scenario.AppAdmin()).PostAsync($"AdminAgency/{agency.AgencyId}/payout-account/verify", null);
        Assert.Equal(PayoutAccountStatus.Verified, State(await Read()));
    }

    [Fact]
    public async Task Only_the_agency_and_the_app_see_its_money()
    {
        var agency = await _scenario.Agency();
        await SetAccount(agency);
        await CounterSale(agency, 100);
        await Settle(agency.AgencyId!.Value);
        var otherAgency = await _scenario.Agency();
        var tourist = await _scenario.Tourist();
        var employee = await _scenario.AgencyUser(agency, Roles.EmployeeAgency);

        Assert.Equal(0, (await Scenario.Value(await _scenario.Client(otherAgency).GetAsync($"Settlement?$filter=agencyId eq {agency.AgencyId}"))).GetArrayLength());
        Assert.Equal(0, (await Scenario.Value(await _scenario.Client(otherAgency).GetAsync($"Ledger?$filter=agencyId eq {agency.AgencyId}"))).GetArrayLength());
        Assert.Equal(HttpStatusCode.Forbidden, (await _scenario.Client(tourist).GetAsync("Settlement")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _scenario.Client(employee).GetAsync("Ledger")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _scenario.Client(tourist).GetAsync($"AdminAgency/{agency.AgencyId}/payout-account")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _scenario.Client(employee).GetAsync("Agency/me/payout-account")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _scenario.Client(otherAgency).GetAsync("Agency/me/payout-account")).StatusCode);
        var app = await Scenario.Value(await _scenario.Client(await _scenario.AppEmployee()).GetAsync($"AdminAgency/{agency.AgencyId}/payout-account"));
        Assert.Equal("Banco Metropolitano", app.GetProperty("bank").GetString());
    }

    [Fact]
    public async Task The_admin_of_the_app_sets_the_commissions_for_the_next_sales()
    {
        var before = await Rates();
        var admin = await _scenario.AppAdmin();
        try
        {
            var invalid = await _scenario.Client(admin).PutAsJsonAsync("Settings/commission-rates",
                new CommissionRatesRequest { Online = 5, Counter = 6 });
            var forbidden = await _scenario.Client(await _scenario.AppEmployee()).PutAsJsonAsync("Settings/commission-rates",
                new CommissionRatesRequest { Online = 12, Counter = 4 });
            var set = await _scenario.Client(admin).PutAsJsonAsync("Settings/commission-rates",
                new CommissionRatesRequest { Online = 12, Counter = 4 });

            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
            Assert.Equal(HttpStatusCode.OK, set.StatusCode);
            var agency = await _scenario.Agency();
            var reserve = await OnlineSale(agency, 100);
            var entry = (await Scenario.Value(await _scenario.Client(agency).GetAsync($"Ledger?$filter=reserveId eq {reserve}")))[0];
            Assert.Equal(12m, entry.GetProperty("commission").GetDecimal());
            var history = await Scenario.Value(await _scenario.Client(admin).GetAsync("Settings/commission-rates/history?$orderby=from desc&$top=2"));
            Assert.Equal(2, history.GetArrayLength());
        }
        finally
        {
            await _scenario.Client(admin).PutAsJsonAsync("Settings/commission-rates",
                new CommissionRatesRequest { Online = before.Online, Counter = before.Counter });
        }
    }
}
