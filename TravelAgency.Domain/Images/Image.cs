using TravelAgency.Core;

namespace TravelAgency.Domain.Images;

public class Image : Entity
{
    public Image(string name, string url)
    {
        Url = url;
        Name = name;
    }

    public string Url { get; set; }

    public string Name { get; set; }
}