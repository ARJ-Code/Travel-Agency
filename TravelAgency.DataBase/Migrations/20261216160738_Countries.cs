using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace TravelAgency.DataBase.Migrations
{
    /// <inheritdoc />
    public partial class Countries : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Countries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    Code3 = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    NameEn = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    NameEs = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Countries", x => x.Id);
                    table.UniqueConstraint("AK_Countries_Code", x => x.Code);
                });

            migrationBuilder.InsertData(
                table: "Countries",
                columns: new[] { "Id", "Code", "Code3", "Currency", "NameEn", "NameEs" },
                values: new object[,]
                {
                    { new Guid("008b1f2a-3e92-7460-0e1c-dc2bb7f829e2"), "MY", "MYS", "MYR", "Malaysia", "Malasia" },
                    { new Guid("00a1115b-5909-9177-dc44-c4c29c7517e3"), "TT", "TTO", "TTD", "Trinidad & Tobago", "Trinidad y Tobago" },
                    { new Guid("00fe3f3d-7b89-02c4-c162-0cf95ea7006c"), "LI", "LIE", "CHF", "Liechtenstein", "Liechtenstein" },
                    { new Guid("04b4aae6-c78c-86cf-2097-e0fa272e7768"), "PM", "SPM", "EUR", "St. Pierre & Miquelon", "San Pedro y Miquelón" },
                    { new Guid("05b3615c-b33f-0000-99f3-792be9ab4cf1"), "SS", "SSD", "SSP", "South Sudan", "Sudán del Sur" },
                    { new Guid("061d7d06-d9e1-b275-836b-f060bc6bf076"), "NR", "NRU", "AUD", "Nauru", "Nauru" },
                    { new Guid("062c2cfb-55fd-c60a-f316-4f85ff42f484"), "SJ", "SJM", "NOK", "Svalbard & Jan Mayen", "Svalbard y Jan Mayen" },
                    { new Guid("07153d8f-637b-3a09-1a5e-6643fdea8517"), "US", "USA", "USD", "United States", "Estados Unidos" },
                    { new Guid("08146ea1-926e-a6e2-672e-dadc1d125b7d"), "RU", "RUS", "RUB", "Russia", "Rusia" },
                    { new Guid("086c7dc5-c1e4-fc16-06b6-183dccf3f239"), "ES", "ESP", "EUR", "Spain", "España" },
                    { new Guid("08db63bb-ef17-cf1d-e13c-56eb000ca3ea"), "EG", "EGY", "EGP", "Egypt", "Egipto" },
                    { new Guid("09f984a0-0745-59a2-fd69-9624cf8a53c8"), "PW", "PLW", "USD", "Palau", "Palaos" },
                    { new Guid("0a3d9881-27e2-80d8-d387-04a659549c70"), "LR", "LBR", "LRD", "Liberia", "Liberia" },
                    { new Guid("0adaa4c3-4fe9-d98f-282f-ce01bcbdbb05"), "IO", "IOT", "USD", "British Indian Ocean Territory", "Territorio Británico del Océano Índico" },
                    { new Guid("0bf3fba3-b9ad-6955-6f89-b6dc29dc150b"), "CR", "CRI", "CRC", "Costa Rica", "Costa Rica" },
                    { new Guid("0c06bf4a-cf1d-2f39-c76b-a0bd745c78bd"), "VU", "VUT", "VUV", "Vanuatu", "Vanuatu" },
                    { new Guid("0c270779-e30e-3526-fbd4-d8872ca65a2b"), "JE", "JEY", "GBP", "Jersey", "Jersey" },
                    { new Guid("0c578e28-5384-b7b7-8601-ac4eba96d05f"), "GA", "GAB", "XAF", "Gabon", "Gabón" },
                    { new Guid("0dda0eca-6ae9-9c25-5b9e-1ef9d70b2c18"), "CH", "CHE", "CHF", "Switzerland", "Suiza" },
                    { new Guid("0e38f413-8349-fdc9-322e-56ba4c577178"), "GQ", "GNQ", "XAF", "Equatorial Guinea", "Guinea Ecuatorial" },
                    { new Guid("0ef69dc2-b2ed-32b6-b0c6-42727141c270"), "MQ", "MTQ", "EUR", "Martinique", "Martinica" },
                    { new Guid("1025daa2-de1a-f6bf-accf-8d3a0b88543a"), "UA", "UKR", "UAH", "Ukraine", "Ucrania" },
                    { new Guid("1084bfb1-e8b9-2175-7112-256ce4b13988"), "NE", "NER", "XOF", "Niger", "Níger" },
                    { new Guid("10ccc8c2-8919-3ced-9052-821f797b4754"), "ZW", "ZWE", "USD", "Zimbabwe", "Zimbabue" },
                    { new Guid("1266c2dc-b29b-414e-30d0-a3795fb1520d"), "AT", "AUT", "EUR", "Austria", "Austria" },
                    { new Guid("1435af32-e5f0-c9fd-a525-1fe794d25eeb"), "LS", "LSO", "LSL", "Lesotho", "Lesoto" },
                    { new Guid("1450f3dc-cd90-2f21-6815-e37450ea9e71"), "RO", "ROU", "RON", "Romania", "Rumanía" },
                    { new Guid("1550f600-8226-dadf-37cd-88d458e9a5c3"), "KN", "KNA", "XCD", "St. Kitts & Nevis", "San Cristóbal y Nieves" },
                    { new Guid("16d250f9-26d6-35f5-c53c-fe9800865d30"), "NU", "NIU", "NZD", "Niue", "Niue" },
                    { new Guid("177c8e7e-1250-9c80-dcd6-0c0eb33b1afc"), "AG", "ATG", "XCD", "Antigua & Barbuda", "Antigua y Barbuda" },
                    { new Guid("17d1c094-3d6e-8c79-9282-add1c5a7018a"), "PN", "PCN", "NZD", "Pitcairn Islands", "Islas Pitcairn" },
                    { new Guid("18c72ba1-6a7d-7aee-c88e-40f0827131a0"), "GW", "GNB", "XOF", "Guinea-Bissau", "Guinea-Bisáu" },
                    { new Guid("1ab92a4b-1a3c-5084-38a1-636be16a2e42"), "EH", "ESH", "MAD", "Western Sahara", "Sáhara Occidental" },
                    { new Guid("1b018d08-034a-6dc6-33fe-70d397456df6"), "CX", "CXR", "AUD", "Christmas Island", "Isla de Navidad" },
                    { new Guid("1c78d57a-3e82-8ac9-9334-4c9777c28de3"), "AQ", "ATA", null, "Antarctica", "Antártida" },
                    { new Guid("1d642f4e-f1aa-99ba-7413-aff38b183092"), "CD", "COD", "CDF", "Congo - Kinshasa", "República Democrática del Congo" },
                    { new Guid("1dab1a8f-d441-3365-0bae-71fdf5e60c2e"), "LV", "LVA", "EUR", "Latvia", "Letonia" },
                    { new Guid("1de348c6-48a8-0620-dd82-2f8737555018"), "PH", "PHL", "PHP", "Philippines", "Filipinas" },
                    { new Guid("1ebd5106-9143-de3b-2dee-aadafcb75e85"), "BT", "BTN", "BTN", "Bhutan", "Bután" },
                    { new Guid("1edc8aae-d115-5d7a-5cd9-0de49b24afc7"), "DJ", "DJI", "DJF", "Djibouti", "Yibuti" },
                    { new Guid("1fcbd07d-378e-f703-a43b-4ef1fc192cef"), "ME", "MNE", "EUR", "Montenegro", "Montenegro" },
                    { new Guid("2040541f-8ad9-4d5f-f1c5-e3d949c35972"), "LB", "LBN", "LBP", "Lebanon", "Líbano" },
                    { new Guid("2092fe83-69a2-7b91-1034-4700383c6124"), "SO", "SOM", "SOS", "Somalia", "Somalia" },
                    { new Guid("210c381d-5e35-5b7f-c049-4857c4cee546"), "PG", "PNG", "PGK", "Papua New Guinea", "Papúa Nueva Guinea" },
                    { new Guid("22364cff-fa3e-10ec-b99d-4ecd406f0f68"), "ZA", "ZAF", "ZAR", "South Africa", "Sudáfrica" },
                    { new Guid("2481bca2-b5da-a778-514d-050f33ea3a60"), "BF", "BFA", "XOF", "Burkina Faso", "Burkina Faso" },
                    { new Guid("24a2ea7b-60be-c4e2-73c6-aa5dda7b3649"), "NL", "NLD", "EUR", "Netherlands", "Países Bajos" },
                    { new Guid("25573054-e457-9b99-7e7b-2dbc0d04f7b7"), "BB", "BRB", "BBD", "Barbados", "Barbados" },
                    { new Guid("265ae725-4b89-70af-8d4d-ebb80f9d3350"), "TM", "TKM", "TMT", "Turkmenistan", "Turkmenistán" },
                    { new Guid("26c82efd-7d88-4286-540a-79af83a01d04"), "UY", "URY", "UYU", "Uruguay", "Uruguay" },
                    { new Guid("288d88be-d1df-2564-0759-ce09c9430b44"), "SY", "SYR", "SYP", "Syria", "Siria" },
                    { new Guid("28ddf7e5-a0cb-b945-c0c4-6aedd5cabd70"), "IQ", "IRQ", "IQD", "Iraq", "Irak" },
                    { new Guid("2921b567-4d4a-6f51-0e18-4d9ba4d2179b"), "LU", "LUX", "EUR", "Luxembourg", "Luxemburgo" },
                    { new Guid("29d742f0-d911-b0cc-eb8f-31db20db1adb"), "BV", "BVT", "NOK", "Bouvet Island", "Isla Bouvet" },
                    { new Guid("29ee28c7-18f6-af2e-72be-9c92310ee880"), "MV", "MDV", "MVR", "Maldives", "Maldivas" },
                    { new Guid("2ad89c66-cbe0-642b-cafe-25ccd25c7d8c"), "QA", "QAT", "QAR", "Qatar", "Catar" },
                    { new Guid("2bfa56bb-b9cf-1c51-dc86-1371ed3c2856"), "IR", "IRN", "IRR", "Iran", "Irán" },
                    { new Guid("2ceeae46-9976-080b-d049-fc88ae383f86"), "CC", "CCK", "AUD", "Cocos (Keeling) Islands", "Islas Cocos" },
                    { new Guid("2eb26225-f1d4-2153-75a9-e6b9bc234a9c"), "ID", "IDN", "IDR", "Indonesia", "Indonesia" },
                    { new Guid("306b922c-e5c1-c907-3af3-9ee11dbb228f"), "HK", "HKG", "HKD", "Hong Kong SAR China", "RAE de Hong Kong (China)" },
                    { new Guid("31cfe679-366f-1ce8-7c6d-2bbd9b67606f"), "MA", "MAR", "MAD", "Morocco", "Marruecos" },
                    { new Guid("335a91d0-2761-1312-398c-bd58d9a8462c"), "IL", "ISR", "ILS", "Israel", "Israel" },
                    { new Guid("33622bd9-b1e2-1cd6-a643-ac6a0def4ba0"), "LT", "LTU", "EUR", "Lithuania", "Lituania" },
                    { new Guid("33ee3284-f7af-eb1f-f52e-bb2fc25ba10b"), "PF", "PYF", "XPF", "French Polynesia", "Polinesia Francesa" },
                    { new Guid("34aea2d0-62e4-3150-f323-5ebb126a1023"), "CA", "CAN", "CAD", "Canada", "Canadá" },
                    { new Guid("35430acd-7b90-1523-ed89-66cc9456a196"), "ZM", "ZMB", "ZMW", "Zambia", "Zambia" },
                    { new Guid("35a7aedb-5c0a-67b8-edf5-fd16ba3191d3"), "AO", "AGO", "AOA", "Angola", "Angola" },
                    { new Guid("35f508e2-d577-5149-01eb-9dd519c8e0cf"), "GD", "GRD", "XCD", "Grenada", "Granada" },
                    { new Guid("36af8049-c377-c3ab-e508-81508aa33761"), "KP", "PRK", "KPW", "North Korea", "Corea del Norte" },
                    { new Guid("39ff784c-1255-1199-39f2-5add520745f3"), "TW", "TWN", "TWD", "Taiwan", "Taiwán" },
                    { new Guid("3a385f6f-f1cc-a8cc-f203-6c772b59ef17"), "DK", "DNK", "DKK", "Denmark", "Dinamarca" },
                    { new Guid("3adf9175-aff4-7cbc-c8b8-aea4716fdc96"), "LK", "LKA", "LKR", "Sri Lanka", "Sri Lanka" },
                    { new Guid("3bff7f8b-0202-8d37-eb45-b875da4b195a"), "GP", "GLP", "EUR", "Guadeloupe", "Guadalupe" },
                    { new Guid("3d61ae0f-b7b7-37c1-46e4-d0e483da0dc7"), "ER", "ERI", "ERN", "Eritrea", "Eritrea" },
                    { new Guid("3e5a6a5d-ac51-c2e0-3763-e85f145824b0"), "VA", "VAT", "EUR", "Vatican City", "Ciudad del Vaticano" },
                    { new Guid("4065723d-1a75-10c6-9880-fbc08a664b7c"), "GR", "GRC", "EUR", "Greece", "Grecia" },
                    { new Guid("40ac3688-f710-8a66-2582-4f122c3182fe"), "FJ", "FJI", "FJD", "Fiji", "Fiyi" },
                    { new Guid("44be01e2-2f8c-9777-d38a-cf57889a6066"), "TR", "TUR", "TRY", "Türkiye", "Turquía" },
                    { new Guid("47e7a334-76c8-58f4-1e25-4d1c79757ff1"), "UG", "UGA", "UGX", "Uganda", "Uganda" },
                    { new Guid("486906ae-aa54-6cce-b961-7e094a8ce7a8"), "EE", "EST", "EUR", "Estonia", "Estonia" },
                    { new Guid("48dc120c-4e72-afe3-edbb-9e336ee02245"), "FI", "FIN", "EUR", "Finland", "Finlandia" },
                    { new Guid("49468cc6-8b10-3666-3811-39ea7bd7790e"), "VE", "VEN", "VES", "Venezuela", "Venezuela" },
                    { new Guid("49857150-0aaf-d920-d07d-9416ba8d8d44"), "TV", "TUV", "AUD", "Tuvalu", "Tuvalu" },
                    { new Guid("4a8e6b1e-23c5-c522-4af6-51eebcbd2e33"), "WS", "WSM", "WST", "Samoa", "Samoa" },
                    { new Guid("4ab6551e-5fed-3b7a-490c-1dc9236410d8"), "MF", "MAF", "EUR", "St. Martin", "San Martín" },
                    { new Guid("4b070257-b7f9-15e4-8553-08de99c231a3"), "AX", "ALA", "EUR", "Åland Islands", "Islas Aland" },
                    { new Guid("4bb25808-e970-026b-070a-75d7397c46f6"), "HR", "HRV", "EUR", "Croatia", "Croacia" },
                    { new Guid("4ca1b6d2-ec31-513b-ff09-aac9cac8e7f2"), "SN", "SEN", "XOF", "Senegal", "Senegal" },
                    { new Guid("4cfcecc9-50eb-196a-7c5a-cc1e32892be6"), "BL", "BLM", "EUR", "St. Barthélemy", "San Bartolomé" },
                    { new Guid("4d0ef229-3102-4dc3-8955-383df417f5ba"), "BW", "BWA", "BWP", "Botswana", "Botsuana" },
                    { new Guid("4fc88b92-5e32-37a2-dbee-76d0a4f2798f"), "VG", "VGB", "USD", "British Virgin Islands", "Islas Vírgenes Británicas" },
                    { new Guid("526b6faf-385f-b922-5e8e-ae746db18470"), "VI", "VIR", "USD", "U.S. Virgin Islands", "Islas Vírgenes de EE. UU." },
                    { new Guid("54c36044-884a-fd99-3a07-4129a2652305"), "CO", "COL", "COP", "Colombia", "Colombia" },
                    { new Guid("5576ade7-5c59-6de6-41f5-312583bc7843"), "SI", "SVN", "EUR", "Slovenia", "Eslovenia" },
                    { new Guid("55b61b8d-ef2f-3ec3-f475-3bad1f1f16e5"), "CV", "CPV", "CVE", "Cape Verde", "Cabo Verde" },
                    { new Guid("561b4780-4fdb-4cd2-efbd-b3162029a420"), "CF", "CAF", "XAF", "Central African Republic", "República Centroafricana" },
                    { new Guid("573e5290-f03b-d79c-ba79-c956459c7f20"), "TL", "TLS", "USD", "Timor-Leste", "Timor-Leste" },
                    { new Guid("5915e0a5-9572-de30-8e02-440fbfd35c71"), "HU", "HUN", "HUF", "Hungary", "Hungría" },
                    { new Guid("5a42ca0a-47ac-b34d-ffd6-650f721384b9"), "SD", "SDN", "SDG", "Sudan", "Sudán" },
                    { new Guid("5a7a2499-df15-baa7-bc49-87d565b08412"), "KG", "KGZ", "KGS", "Kyrgyzstan", "Kirguistán" },
                    { new Guid("5db00f66-ebbd-2885-b0df-6bee33ba3745"), "HM", "HMD", "AUD", "Heard & McDonald Islands", "Islas Heard y McDonald" },
                    { new Guid("5ec9736a-5ff2-0733-14d4-690c508fc64b"), "BZ", "BLZ", "BZD", "Belize", "Belice" },
                    { new Guid("5fba589d-218e-b55a-f618-1e2536e0970c"), "AL", "ALB", "ALL", "Albania", "Albania" },
                    { new Guid("5fc498e3-5b45-28af-5eeb-c4ea06eef85b"), "NG", "NGA", "NGN", "Nigeria", "Nigeria" },
                    { new Guid("63e2b662-8781-d910-5aa2-45b9aa097d5b"), "NP", "NPL", "NPR", "Nepal", "Nepal" },
                    { new Guid("68650889-118b-c052-5d27-f7e915134ec8"), "LY", "LBY", "LYD", "Libya", "Libia" },
                    { new Guid("68bd68fd-3681-0203-f916-befaad194c30"), "NC", "NCL", "XPF", "New Caledonia", "Nueva Caledonia" },
                    { new Guid("693974aa-4498-e38d-f6d7-51f522dda4c3"), "SX", "SXM", "XCG", "Sint Maarten", "Sint Maarten" },
                    { new Guid("6ad9292b-41e4-c6dd-d908-ef7f4c4eb8e1"), "DE", "DEU", "EUR", "Germany", "Alemania" },
                    { new Guid("6d7aa961-3605-7e03-32e0-16722f7082f5"), "CZ", "CZE", "CZK", "Czechia", "Chequia" },
                    { new Guid("6ffa5d09-6318-9a4b-244d-1402b3ba3511"), "IM", "IMN", "GBP", "Isle of Man", "Isla de Man" },
                    { new Guid("708b0325-177d-4cc0-95e3-e4c1bb1199d3"), "KW", "KWT", "KWD", "Kuwait", "Kuwait" },
                    { new Guid("70ddd0e7-ef1d-292a-8cb7-980a2096748d"), "BD", "BGD", "BDT", "Bangladesh", "Bangladés" },
                    { new Guid("72d8fbc0-15d6-8f6e-2a37-2edf7f31d7fc"), "GB", "GBR", "GBP", "United Kingdom", "Reino Unido" },
                    { new Guid("7455780b-7660-04bb-d257-bc677800d26b"), "BA", "BIH", "BAM", "Bosnia & Herzegovina", "Bosnia y Herzegovina" },
                    { new Guid("746fee9f-830d-d7c4-304a-4120709ab3b7"), "BM", "BMU", "BMD", "Bermuda", "Bermudas" },
                    { new Guid("75f17eab-19ee-7c4b-036b-6db49eb4e234"), "BN", "BRN", "BND", "Brunei", "Brunéi" },
                    { new Guid("76ee1b8a-4a08-2694-6d3f-37ff427bc8d2"), "KY", "CYM", "KYD", "Cayman Islands", "Islas Caimán" },
                    { new Guid("772a7d4b-c9cb-e9b7-252f-fcb05623b43f"), "DO", "DOM", "DOP", "Dominican Republic", "República Dominicana" },
                    { new Guid("77eb565f-2d42-2145-2bab-db867eb97eb3"), "GT", "GTM", "GTQ", "Guatemala", "Guatemala" },
                    { new Guid("7835c9fc-0ed6-d264-5932-269da2f21c9e"), "GU", "GUM", "USD", "Guam", "Guam" },
                    { new Guid("786795df-25db-d57a-9666-4a71dd3959bd"), "MK", "MKD", "MKD", "North Macedonia", "Macedonia del Norte" },
                    { new Guid("792f7d9d-6235-ba78-f467-c3cac0c13541"), "TH", "THA", "THB", "Thailand", "Tailandia" },
                    { new Guid("7961a445-0dd5-587f-70eb-5f3731ba156b"), "NA", "NAM", "NAD", "Namibia", "Namibia" },
                    { new Guid("7b0811f1-e10e-9f6b-6463-3e926aa16e5f"), "FK", "FLK", "FKP", "Falkland Islands", "Islas Malvinas" },
                    { new Guid("7c1fdd81-122b-75a2-7f4a-168ec145b6f9"), "KI", "KIR", "AUD", "Kiribati", "Kiribati" },
                    { new Guid("7cfb85e6-a629-796c-bb60-bb278f42caaa"), "LC", "LCA", "XCD", "St. Lucia", "Santa Lucía" },
                    { new Guid("7e038948-eeb8-1645-c841-982b8c0a7cea"), "MX", "MEX", "MXN", "Mexico", "México" },
                    { new Guid("7e92a99e-ead4-514c-8760-9675713e7378"), "GI", "GIB", "GIP", "Gibraltar", "Gibraltar" },
                    { new Guid("7eff86cb-a9b7-70d1-fb42-e51b7840ff08"), "FO", "FRO", "DKK", "Faroe Islands", "Islas Feroe" },
                    { new Guid("80433e27-5e93-f97e-341c-4ebc9d0a1478"), "MU", "MUS", "MUR", "Mauritius", "Mauricio" },
                    { new Guid("81146724-b53f-8d47-45c1-06b1d485c654"), "SL", "SLE", "SLE", "Sierra Leone", "Sierra Leona" },
                    { new Guid("82fd2dc2-2228-898e-207e-fa7ed13ce22c"), "GF", "GUF", "EUR", "French Guiana", "Guayana Francesa" },
                    { new Guid("837568c1-6b40-1c79-c494-3e763ef33f42"), "GE", "GEO", "GEL", "Georgia", "Georgia" },
                    { new Guid("83845085-9828-bcfe-df51-1a591a50cde5"), "MH", "MHL", "USD", "Marshall Islands", "Islas Marshall" },
                    { new Guid("8459bcd8-8797-db94-ea41-6982d392e1cc"), "CN", "CHN", "CNY", "China", "China" },
                    { new Guid("8459d864-eb8b-2cf4-fce8-95ee7c8f7582"), "PA", "PAN", "PAB", "Panama", "Panamá" },
                    { new Guid("87d1e7d2-042e-7584-135e-566ed0e5f5db"), "YT", "MYT", "EUR", "Mayotte", "Mayotte" },
                    { new Guid("886080a3-bbba-d795-3100-eafe1959accc"), "MW", "MWI", "MWK", "Malawi", "Malaui" },
                    { new Guid("88ed7508-d5e6-b0ed-df30-9861b8c8d0b4"), "TJ", "TJK", "TJS", "Tajikistan", "Tayikistán" },
                    { new Guid("894d9721-3d43-337e-494a-5e2db6212841"), "YE", "YEM", "YER", "Yemen", "Yemen" },
                    { new Guid("8a0465ac-900a-2af6-c59d-06759270a6a7"), "GM", "GMB", "GMD", "Gambia", "Gambia" },
                    { new Guid("8b575092-42cd-b200-90a4-1e9cc6deaf6e"), "TO", "TON", "TOP", "Tonga", "Tonga" },
                    { new Guid("8b6d80eb-d845-72a9-27a2-577c282ecfc7"), "KH", "KHM", "KHR", "Cambodia", "Camboya" },
                    { new Guid("8c371be2-92ee-bb0b-0ba5-923236abbbb3"), "RW", "RWA", "RWF", "Rwanda", "Ruanda" },
                    { new Guid("8cc6d4e4-6fca-5226-c823-442c034fb486"), "KR", "KOR", "KRW", "South Korea", "Corea del Sur" },
                    { new Guid("8d546a06-7895-05af-2479-2f9e5f008678"), "MG", "MDG", "MGA", "Madagascar", "Madagascar" },
                    { new Guid("8fb38633-11cb-4ed6-26ae-76b26d792a74"), "TC", "TCA", "USD", "Turks & Caicos Islands", "Islas Turcas y Caicos" },
                    { new Guid("90bc51ba-2e9f-de72-2ef2-4e5b9c627966"), "BY", "BLR", "BYN", "Belarus", "Bielorrusia" },
                    { new Guid("9366308a-af65-9018-57e6-642527b91bd1"), "SM", "SMR", "EUR", "San Marino", "San Marino" },
                    { new Guid("9386ab1c-72ce-f523-fe73-bb73464bc89a"), "ML", "MLI", "XOF", "Mali", "Mali" },
                    { new Guid("96a5892a-2edb-d590-382e-39708ec4fb23"), "SR", "SUR", "SRD", "Suriname", "Surinam" },
                    { new Guid("97d331ba-bb56-99ba-1ca4-ac4ab6e1b339"), "MC", "MCO", "EUR", "Monaco", "Mónaco" },
                    { new Guid("989438ca-b7bb-7761-a1b3-f7eb5387b868"), "JO", "JOR", "JOD", "Jordan", "Jordania" },
                    { new Guid("996e874b-29a0-0dec-e40a-f8ece2c4a1d2"), "CI", "CIV", "XOF", "Côte d’Ivoire", "Côte d’Ivoire" },
                    { new Guid("9a8d2d9c-8394-97b8-1570-544505d72d0c"), "BE", "BEL", "EUR", "Belgium", "Bélgica" },
                    { new Guid("9ac044d7-4016-36bd-dd6c-77b6dce65235"), "PL", "POL", "PLN", "Poland", "Polonia" },
                    { new Guid("9be4ac7b-9a48-b1ee-74ff-7e35a3082f45"), "GH", "GHA", "GHS", "Ghana", "Ghana" },
                    { new Guid("9cf77d74-6d99-d1af-9594-c20ab0f49440"), "TK", "TKL", "NZD", "Tokelau", "Tokelau" },
                    { new Guid("9df685a5-780f-5eb9-d047-7b4ff7de882f"), "MT", "MLT", "EUR", "Malta", "Malta" },
                    { new Guid("9e96be80-c839-cb6d-8edf-3f560324776f"), "BG", "BGR", "BGN", "Bulgaria", "Bulgaria" },
                    { new Guid("9f839547-b6cd-78a1-61ab-e1fdc841bf90"), "MO", "MAC", "MOP", "Macao SAR China", "RAE de Macao (China)" },
                    { new Guid("a236b513-2262-b9ba-18e3-80f7c68434cd"), "AF", "AFG", "AFN", "Afghanistan", "Afganistán" },
                    { new Guid("a26bb51f-9a5d-a50b-ea6d-08c6d355f2e0"), "FM", "FSM", "USD", "Micronesia", "Micronesia" },
                    { new Guid("a32f94f2-5cfc-bf18-1808-11f28b768928"), "LA", "LAO", "LAK", "Laos", "Laos" },
                    { new Guid("a519155f-f646-ae61-570c-d3c5f4cc6d10"), "SA", "SAU", "SAR", "Saudi Arabia", "Arabia Saudí" },
                    { new Guid("a722f1b3-6143-1371-e501-eb345f15ab0d"), "PR", "PRI", "USD", "Puerto Rico", "Puerto Rico" },
                    { new Guid("a8aaa329-8040-2bd3-1dc2-6916a3cf269e"), "DZ", "DZA", "DZD", "Algeria", "Argelia" },
                    { new Guid("aace5597-b240-52d8-067e-3cedaad5317d"), "TD", "TCD", "XAF", "Chad", "Chad" },
                    { new Guid("af66e46a-17d8-7d50-49a3-08bc18cf11b1"), "IE", "IRL", "EUR", "Ireland", "Irlanda" },
                    { new Guid("b1c8d9e9-b2c6-728d-d8f2-3942a7495d2c"), "MZ", "MOZ", "MZN", "Mozambique", "Mozambique" },
                    { new Guid("b3b1fce0-8efc-57ab-d279-56d8f677d3e9"), "AS", "ASM", "USD", "American Samoa", "Samoa Americana" },
                    { new Guid("b3f19e19-82c5-a5a2-11a0-191fc856602c"), "PE", "PER", "PEN", "Peru", "Perú" },
                    { new Guid("b432ce5c-4332-5965-174f-e1fcb05dded3"), "PT", "PRT", "EUR", "Portugal", "Portugal" },
                    { new Guid("b6280603-e531-c79a-4dc1-5161a1292c1e"), "EC", "ECU", "USD", "Ecuador", "Ecuador" },
                    { new Guid("b66d9b61-8449-2fd2-893d-bea37b42df68"), "VC", "VCT", "XCD", "St. Vincent & Grenadines", "San Vicente y las Granadinas" },
                    { new Guid("b90f911f-170b-b54b-832c-200bcb46ab78"), "CU", "CUB", "CUP", "Cuba", "Cuba" },
                    { new Guid("ba04e345-fce0-2b72-3c86-6eb13618b998"), "OM", "OMN", "OMR", "Oman", "Omán" },
                    { new Guid("bd067656-9241-ebad-5a3b-1ca2f3db5691"), "SB", "SLB", "SBD", "Solomon Islands", "Islas Salomón" },
                    { new Guid("bda36584-bbbc-b4c1-f2d9-a0ab6d285c12"), "WF", "WLF", "XPF", "Wallis & Futuna", "Wallis y Futuna" },
                    { new Guid("be45484a-b52a-d24e-ea03-8272e4797a7e"), "NZ", "NZL", "NZD", "New Zealand", "Nueva Zelanda" },
                    { new Guid("c2763cc6-40a1-f132-bbcc-20db6dd9b958"), "CM", "CMR", "XAF", "Cameroon", "Camerún" },
                    { new Guid("c38ba693-1754-be55-e8bf-29861b1bf098"), "IN", "IND", "INR", "India", "India" },
                    { new Guid("c40adfb8-73a5-6a04-be84-ad07d9b29918"), "IT", "ITA", "EUR", "Italy", "Italia" },
                    { new Guid("c52e07e7-a2d2-2279-b2c9-2ea599e58238"), "MD", "MDA", "MDL", "Moldova", "Moldavia" },
                    { new Guid("c73e5710-7e2a-74a1-be44-e99c259671d8"), "NF", "NFK", "AUD", "Norfolk Island", "Isla Norfolk" },
                    { new Guid("c8d5fe1c-625c-b384-3e25-cf96853c4266"), "HT", "HTI", "HTG", "Haiti", "Haití" },
                    { new Guid("caaeb03c-a3a8-6377-6985-e78a1830a8e3"), "BI", "BDI", "BIF", "Burundi", "Burundi" },
                    { new Guid("cad24f9a-af4b-3170-33d8-c377ffc502ce"), "ST", "STP", "STN", "São Tomé & Príncipe", "Santo Tomé y Príncipe" },
                    { new Guid("cc681277-4fc1-a5c6-2a39-6292a4e480e3"), "JP", "JPN", "JPY", "Japan", "Japón" },
                    { new Guid("cdb1d4e2-d9ac-42d2-4b69-69a914dca098"), "TF", "ATF", "EUR", "French Southern Territories", "Territorios Australes Franceses" },
                    { new Guid("ce86419d-816e-a744-3fc7-f8483f5e5049"), "BR", "BRA", "BRL", "Brazil", "Brasil" },
                    { new Guid("cec15911-ed0f-d90a-bf07-3292e5fbccbe"), "ET", "ETH", "ETB", "Ethiopia", "Etiopía" },
                    { new Guid("cf2c9021-c109-9145-d0ee-544ec545e647"), "RE", "REU", "EUR", "Réunion", "Reunión" },
                    { new Guid("cf39e83d-d7ae-e0ed-fe89-3c863af4ece5"), "SC", "SYC", "SCR", "Seychelles", "Seychelles" },
                    { new Guid("cfd2b321-306d-f0b1-9cda-9976c7602c94"), "TG", "TGO", "XOF", "Togo", "Togo" },
                    { new Guid("cff0d10d-ae7e-3e21-3e12-da615300efcf"), "KM", "COM", "KMF", "Comoros", "Comoras" },
                    { new Guid("d0100525-a94a-9896-e1dd-6cbdde5d51d5"), "AM", "ARM", "AMD", "Armenia", "Armenia" },
                    { new Guid("d1223fd6-3b40-f303-ca43-dbc0a9d21f0f"), "TZ", "TZA", "TZS", "Tanzania", "Tanzania" },
                    { new Guid("d1f5e032-0e57-d125-51df-1cf293e06905"), "BQ", "BES", "USD", "Caribbean Netherlands", "Caribe neerlandés" },
                    { new Guid("d23b1c4c-1efb-6d00-7749-d756cba950e7"), "DM", "DMA", "XCD", "Dominica", "Dominica" },
                    { new Guid("d31b6cb5-a0ff-cbfb-7741-0200707cc359"), "UZ", "UZB", "UZS", "Uzbekistan", "Uzbekistán" },
                    { new Guid("d621253c-5630-76aa-53fe-87955c9eed0e"), "SK", "SVK", "EUR", "Slovakia", "Eslovaquia" },
                    { new Guid("d68ddb23-36d5-916e-3174-b9c8602d05d0"), "SZ", "SWZ", "SZL", "Eswatini", "Esuatini" },
                    { new Guid("d818c54f-6e6c-a09a-d71f-d28162cedb1f"), "MS", "MSR", "XCD", "Montserrat", "Montserrat" },
                    { new Guid("d9b3f727-4f26-4cb2-9b5d-5677b25e6d8f"), "BS", "BHS", "BSD", "Bahamas", "Bahamas" },
                    { new Guid("da5dc7f7-052d-f999-e788-4a92cd92a725"), "NO", "NOR", "NOK", "Norway", "Noruega" },
                    { new Guid("db03a56a-dda1-54fb-2025-c727815fb4a8"), "JM", "JAM", "JMD", "Jamaica", "Jamaica" },
                    { new Guid("dc3fd13d-55e2-8587-63e3-858bd709d9a4"), "MM", "MMR", "MMK", "Myanmar (Burma)", "Myanmar (Birmania)" },
                    { new Guid("dc8795ef-7550-75ca-f2d8-adfb5eb3893a"), "SG", "SGP", "SGD", "Singapore", "Singapur" },
                    { new Guid("dda8e238-5f13-d34e-f1b4-e023695a366e"), "GS", "SGS", "GBP", "South Georgia & South Sandwich Islands", "Islas Georgia del Sur y Sandwich del Sur" },
                    { new Guid("debb9a0e-1a54-fa13-e35b-5cc0e36a313d"), "AR", "ARG", "ARS", "Argentina", "Argentina" },
                    { new Guid("e2a83e16-527d-63a0-2adb-9a4ff79d8ecf"), "IS", "ISL", "ISK", "Iceland", "Islandia" },
                    { new Guid("e3fa2617-b198-f8df-821b-16b33e64e0d0"), "PY", "PRY", "PYG", "Paraguay", "Paraguay" },
                    { new Guid("e7036504-b342-e630-77ed-f3b46b013e2f"), "PK", "PAK", "PKR", "Pakistan", "Pakistán" },
                    { new Guid("e7349c15-41a3-861c-6b53-d992e339ef65"), "AI", "AIA", "XCD", "Anguilla", "Anguila" },
                    { new Guid("e8001b96-3c80-28b9-1614-a92bc5249a42"), "SH", "SHN", "SHP", "St. Helena", "Santa Elena" },
                    { new Guid("e886e144-f7d9-de6e-4616-09d481c74f27"), "AE", "ARE", "AED", "United Arab Emirates", "Emiratos Árabes Unidos" },
                    { new Guid("e8c6a5f3-d74d-f88d-e723-d9bcd24b884d"), "KE", "KEN", "KES", "Kenya", "Kenia" },
                    { new Guid("e99f7b2f-6733-4d3e-5b72-68380245146c"), "SE", "SWE", "SEK", "Sweden", "Suecia" },
                    { new Guid("ea3f33e4-851f-3268-f02e-fe8b0d31d586"), "NI", "NIC", "NIO", "Nicaragua", "Nicaragua" },
                    { new Guid("eb872b56-b2b3-ade4-e106-0997fd16783d"), "CW", "CUW", "XCG", "Curaçao", "Curazao" },
                    { new Guid("ebcca794-34a3-b9aa-ce1b-9f264c0b6e22"), "SV", "SLV", "USD", "El Salvador", "El Salvador" },
                    { new Guid("ebcf1784-2454-990a-9974-98071e73f85f"), "CG", "COG", "XAF", "Congo - Brazzaville", "Congo" },
                    { new Guid("ebe31623-67e0-f071-692c-11670d65e85d"), "GN", "GIN", "GNF", "Guinea", "Guinea" },
                    { new Guid("ec30ac53-9eff-6e3a-cc60-c39de65dba81"), "AD", "AND", "EUR", "Andorra", "Andorra" },
                    { new Guid("ec665488-b66b-f8d8-d3df-a62dd1003f49"), "BH", "BHR", "BHD", "Bahrain", "Baréin" },
                    { new Guid("ec8229ec-2cc2-7566-ce36-92ad7949b73c"), "CY", "CYP", "EUR", "Cyprus", "Chipre" },
                    { new Guid("ed1fc3dc-7514-7ad3-b076-e89c5ff9e9c6"), "KZ", "KAZ", "KZT", "Kazakhstan", "Kazajistán" },
                    { new Guid("ed808b4f-308c-675d-8fd0-5869c7d89731"), "MP", "MNP", "USD", "Northern Mariana Islands", "Islas Marianas del Norte" },
                    { new Guid("ee335550-41e9-7778-789f-d28a9c2ee607"), "RS", "SRB", "RSD", "Serbia", "Serbia" },
                    { new Guid("eee19161-7d88-9a5e-99b1-2f041fb5f0c7"), "TN", "TUN", "TND", "Tunisia", "Túnez" },
                    { new Guid("eeef2ecd-9fb8-7e9f-809b-1ace7ffbd985"), "CK", "COK", "NZD", "Cook Islands", "Islas Cook" },
                    { new Guid("ef3afae4-d389-d965-570d-741c08a28768"), "PS", "PSE", "ILS", "Palestinian Territories", "Territorios Palestinos" },
                    { new Guid("ef8b37fe-9d45-a5ab-ffb1-b6c2c8654d4c"), "FR", "FRA", "EUR", "France", "Francia" },
                    { new Guid("ef8ba014-0fa8-87e6-f5eb-b9c6c087cfaa"), "BO", "BOL", "BOB", "Bolivia", "Bolivia" },
                    { new Guid("f0971a39-6d2d-1693-08fe-65ffdf58f917"), "AW", "ABW", "AWG", "Aruba", "Aruba" },
                    { new Guid("f0c72365-724e-59c0-2f00-463b7df44059"), "GL", "GRL", "DKK", "Greenland", "Groenlandia" },
                    { new Guid("f0ec006d-7c07-6e5b-87c4-31c14960559a"), "AU", "AUS", "AUD", "Australia", "Australia" },
                    { new Guid("f33f699f-2cf2-8468-6190-2ebaf05b2ae2"), "UM", "UMI", "USD", "U.S. Outlying Islands", "Islas menores alejadas de EE. UU." },
                    { new Guid("f5e37fbd-aa94-a478-67a2-be12e0daddba"), "AZ", "AZE", "AZN", "Azerbaijan", "Azerbaiyán" },
                    { new Guid("f8f07802-d9f2-baa1-9a90-d72a4a908dd1"), "HN", "HND", "HNL", "Honduras", "Honduras" },
                    { new Guid("f963e464-e7f0-c774-47de-b4aaf5575d18"), "GG", "GGY", "GBP", "Guernsey", "Guernesey" },
                    { new Guid("f99b39a2-47c4-5152-d2a0-0113bf10fff8"), "MR", "MRT", "MRU", "Mauritania", "Mauritania" },
                    { new Guid("fb9f453e-1704-58af-7ef1-de66ec01fa36"), "MN", "MNG", "MNT", "Mongolia", "Mongolia" },
                    { new Guid("fcde4753-4281-3113-da64-d55b2ec3ff52"), "CL", "CHL", "CLP", "Chile", "Chile" },
                    { new Guid("fce982d7-1849-c309-0902-29aa7bd2dbb5"), "BJ", "BEN", "XOF", "Benin", "Benín" },
                    { new Guid("fdcd6063-98fd-31ef-c95d-088225db832a"), "GY", "GUY", "GYD", "Guyana", "Guyana" },
                    { new Guid("fffd2706-16f3-9a04-6dc9-9825ac09acb4"), "VN", "VNM", "VND", "Vietnam", "Vietnam" }
                });

            // the new columns, filled from the old texts before these are dropped
            migrationBuilder.AddColumn<string>(name: "NationalityCode", table: "UserIdentities",
                type: "character varying(2)", nullable: true);
            migrationBuilder.AddColumn<string>(name: "NationalityCode", table: "Travelers",
                type: "character varying(2)", nullable: true);
            migrationBuilder.AddColumn<string>(name: "CountryCode", table: "Cities",
                type: "character varying(2)", nullable: true);
            migrationBuilder.AddColumn<string>(name: "CountryCode", table: "Agencies",
                type: "character varying(2)", nullable: true);

            // a text is a country when it is its code (CU, CUB) or its name in English or Spanish, in any
            // case; an agency without a country (registered before it was asked) keeps none. Any other text
            // stops the migration: fix it (or map it here) and run it again.
            migrationBuilder.Sql("""
                UPDATE "UserIdentities" t SET "NationalityCode" = c."Code" FROM "Countries" c
                WHERE lower(trim(t."Nationality")) IN (lower(c."Code"), lower(c."Code3"), lower(c."NameEn"), lower(c."NameEs"));
                UPDATE "Travelers" t SET "NationalityCode" = c."Code" FROM "Countries" c
                WHERE lower(trim(t."Nationality")) IN (lower(c."Code"), lower(c."Code3"), lower(c."NameEn"), lower(c."NameEs"));
                UPDATE "Cities" t SET "CountryCode" = c."Code" FROM "Countries" c
                WHERE lower(trim(t."Country")) IN (lower(c."Code"), lower(c."Code3"), lower(c."NameEn"), lower(c."NameEs"));
                UPDATE "Agencies" t SET "CountryCode" = c."Code" FROM "Countries" c
                WHERE lower(trim(t."Country")) IN (lower(c."Code"), lower(c."Code3"), lower(c."NameEn"), lower(c."NameEs"));

                DO $$
                DECLARE unknown text;
                BEGIN
                    SELECT string_agg(DISTINCT v, ', ') INTO unknown FROM (
                        SELECT "Nationality" AS v FROM "UserIdentities" WHERE "NationalityCode" IS NULL
                        UNION SELECT "Nationality" FROM "Travelers" WHERE "NationalityCode" IS NULL
                        UNION SELECT "Country" FROM "Cities" WHERE "CountryCode" IS NULL
                        UNION SELECT "Country" FROM "Agencies" WHERE "CountryCode" IS NULL AND trim("Country") <> ''
                    ) x;
                    IF unknown IS NOT NULL THEN
                        RAISE EXCEPTION 'These countries or nationalities are not in the catalog: %', unknown;
                    END IF;
                END $$;
                """);

            migrationBuilder.AlterColumn<string>(name: "NationalityCode", table: "UserIdentities",
                type: "character varying(2)", nullable: false, oldClrType: typeof(string),
                oldType: "character varying(2)", oldNullable: true);
            migrationBuilder.AlterColumn<string>(name: "NationalityCode", table: "Travelers",
                type: "character varying(2)", nullable: false, oldClrType: typeof(string),
                oldType: "character varying(2)", oldNullable: true);
            migrationBuilder.AlterColumn<string>(name: "CountryCode", table: "Cities",
                type: "character varying(2)", nullable: false, oldClrType: typeof(string),
                oldType: "character varying(2)", oldNullable: true);

            migrationBuilder.DropIndex(name: "IX_UserIdentities_IdentityDocument_Nationality", table: "UserIdentities");
            migrationBuilder.DropIndex(name: "IX_Travelers_TouristId_IdentityDocument_Nationality", table: "Travelers");
            migrationBuilder.DropIndex(name: "IX_Cities_Name_Country", table: "Cities");

            migrationBuilder.DropColumn(name: "Nationality", table: "UserIdentities");
            migrationBuilder.DropColumn(name: "Nationality", table: "Travelers");
            migrationBuilder.DropColumn(name: "Country", table: "Cities");
            migrationBuilder.DropColumn(name: "Country", table: "Agencies");

            migrationBuilder.CreateIndex(
                name: "IX_UserIdentities_IdentityDocument_NationalityCode",
                table: "UserIdentities",
                columns: new[] { "IdentityDocument", "NationalityCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserIdentities_NationalityCode",
                table: "UserIdentities",
                column: "NationalityCode");

            migrationBuilder.CreateIndex(
                name: "IX_Travelers_NationalityCode",
                table: "Travelers",
                column: "NationalityCode");

            migrationBuilder.CreateIndex(
                name: "IX_Travelers_TouristId_IdentityDocument_NationalityCode",
                table: "Travelers",
                columns: new[] { "TouristId", "IdentityDocument", "NationalityCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Cities_CountryCode",
                table: "Cities",
                column: "CountryCode");

            migrationBuilder.CreateIndex(
                name: "IX_Cities_Name_CountryCode",
                table: "Cities",
                columns: new[] { "Name", "CountryCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Agencies_CountryCode",
                table: "Agencies",
                column: "CountryCode");

            migrationBuilder.CreateIndex(
                name: "IX_Countries_Id",
                table: "Countries",
                column: "Id",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Agencies_Countries_CountryCode",
                table: "Agencies",
                column: "CountryCode",
                principalTable: "Countries",
                principalColumn: "Code",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Cities_Countries_CountryCode",
                table: "Cities",
                column: "CountryCode",
                principalTable: "Countries",
                principalColumn: "Code",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Travelers_Countries_NationalityCode",
                table: "Travelers",
                column: "NationalityCode",
                principalTable: "Countries",
                principalColumn: "Code",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_UserIdentities_Countries_NationalityCode",
                table: "UserIdentities",
                column: "NationalityCode",
                principalTable: "Countries",
                principalColumn: "Code",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Nationality",
                table: "UserIdentities",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Nationality",
                table: "Travelers",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Country",
                table: "Cities",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Country",
                table: "Agencies",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            // the English name of each country back as the text
            migrationBuilder.Sql("""
                UPDATE "UserIdentities" t SET "Nationality" = c."NameEn" FROM "Countries" c WHERE c."Code" = t."NationalityCode";
                UPDATE "Travelers" t SET "Nationality" = c."NameEn" FROM "Countries" c WHERE c."Code" = t."NationalityCode";
                UPDATE "Cities" t SET "Country" = c."NameEn" FROM "Countries" c WHERE c."Code" = t."CountryCode";
                UPDATE "Agencies" t SET "Country" = c."NameEn" FROM "Countries" c WHERE c."Code" = t."CountryCode";
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_Agencies_Countries_CountryCode",
                table: "Agencies");

            migrationBuilder.DropForeignKey(
                name: "FK_Cities_Countries_CountryCode",
                table: "Cities");

            migrationBuilder.DropForeignKey(
                name: "FK_Travelers_Countries_NationalityCode",
                table: "Travelers");

            migrationBuilder.DropForeignKey(
                name: "FK_UserIdentities_Countries_NationalityCode",
                table: "UserIdentities");

            migrationBuilder.DropTable(
                name: "Countries");

            migrationBuilder.DropIndex(
                name: "IX_UserIdentities_IdentityDocument_NationalityCode",
                table: "UserIdentities");

            migrationBuilder.DropIndex(
                name: "IX_UserIdentities_NationalityCode",
                table: "UserIdentities");

            migrationBuilder.DropIndex(
                name: "IX_Travelers_NationalityCode",
                table: "Travelers");

            migrationBuilder.DropIndex(
                name: "IX_Travelers_TouristId_IdentityDocument_NationalityCode",
                table: "Travelers");

            migrationBuilder.DropIndex(
                name: "IX_Cities_CountryCode",
                table: "Cities");

            migrationBuilder.DropIndex(
                name: "IX_Cities_Name_CountryCode",
                table: "Cities");

            migrationBuilder.DropIndex(
                name: "IX_Agencies_CountryCode",
                table: "Agencies");

            migrationBuilder.DropColumn(
                name: "NationalityCode",
                table: "UserIdentities");

            migrationBuilder.DropColumn(
                name: "NationalityCode",
                table: "Travelers");

            migrationBuilder.DropColumn(
                name: "CountryCode",
                table: "Cities");

            migrationBuilder.DropColumn(
                name: "CountryCode",
                table: "Agencies");

            migrationBuilder.CreateIndex(
                name: "IX_UserIdentities_IdentityDocument_Nationality",
                table: "UserIdentities",
                columns: new[] { "IdentityDocument", "Nationality" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Travelers_TouristId_IdentityDocument_Nationality",
                table: "Travelers",
                columns: new[] { "TouristId", "IdentityDocument", "Nationality" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Cities_Name_Country",
                table: "Cities",
                columns: new[] { "Name", "Country" },
                unique: true);
        }
    }
}
