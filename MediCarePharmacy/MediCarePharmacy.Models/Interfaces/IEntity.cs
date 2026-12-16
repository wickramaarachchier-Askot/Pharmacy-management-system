namespace MediCarePharmacy.Models.Interfaces;

/// <summary>Implemented by entities that have an integer identity key.</summary>
public interface IEntity
{
    int Id { get; }
}

/// <summary>Provides the current date/time. Allows deterministic unit tests.</summary>
public interface IClock
{
    DateTime Now { get; }
    DateTime Today { get; }
}

public sealed class SystemClock : IClock
{
    public DateTime Now => DateTime.Now;
    public DateTime Today => DateTime.Today;
}
