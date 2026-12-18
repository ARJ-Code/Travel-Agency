namespace TravelAgency.Seed.Demo;

// The names of the people of the demo, combined with a fixed random seed
internal static class DemoNames
{
    public static readonly string[] First =
    [
        "Sofia", "Mateo", "Valentina", "Santiago", "Camila", "Sebastian", "Isabella", "Diego", "Lucia", "Daniel",
        "Martina", "Alejandro", "Emma", "Nicolas", "Olivia", "Gabriel", "Mia", "Samuel", "Elena", "Adrian",
        "Laura", "Hugo", "Clara", "Leo", "Paula", "Marco", "Julia", "Thomas", "Ana", "Lucas", "Chloe", "Noah",
        "Amelia", "Ethan", "Grace", "Liam", "Hannah", "Oscar", "Irene", "Bruno"
    ];

    public static readonly string[] Last =
    [
        "Garcia", "Rodriguez", "Martinez", "Lopez", "Gonzalez", "Perez", "Sanchez", "Ramirez", "Torres", "Flores",
        "Rivera", "Gomez", "Diaz", "Morales", "Ortiz", "Castillo", "Romero", "Herrera", "Medina", "Vargas",
        "Smith", "Johnson", "Brown", "Miller", "Wilson", "Rossi", "Bianchi", "Dubois", "Martin", "Silva"
    ];

    // the countries that issued the documents of the people
    public static readonly string[] Nationalities = ["US", "MX", "ES", "CU", "AR", "CO", "PE", "IT", "FR", "CA"];

    public static string Person(Random random) =>
        $"{First[random.Next(First.Length)]} {Last[random.Next(Last.Length)]} {Last[random.Next(Last.Length)]}";
}
