namespace TravelAgency.Core;

// An entity that can be switched off instead of deleted: the public queries only show the active ones
// and only the active ones can be sold. Its managers still see the inactive ones, to activate them again.
public interface IActivatable
{
    bool IsActive { get; set; }
}
