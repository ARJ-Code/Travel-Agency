using TravelAgency.Core;

namespace TravelAgency.Domain;

// A country of ISO 3166-1, from the catalog of TravelAgency.DataBase/Catalogs/countries.json (Unicode
// CLDR): read only, the same in every environment. Others refer to it by its code (CU), not its id.
public class Country : Entity
{
    public Country(string code, string code3, string nameEn, string nameEs, string? currency)
    {
        Code = code;
        Code3 = code3;
        NameEn = nameEn;
        NameEs = nameEs;
        Currency = currency;
    }

    // ISO 3166-1 alpha-2
    public string Code { get; set; }

    // ISO 3166-1 alpha-3
    public string Code3 { get; set; }

    public string NameEn { get; set; }

    public string NameEs { get; set; }

    // ISO 4217 code of its current currency (null: none, like Antarctica)
    public string? Currency { get; set; }
}
