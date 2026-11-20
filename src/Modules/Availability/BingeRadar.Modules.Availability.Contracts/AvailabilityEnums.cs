namespace BingeRadar.Modules.Availability.Contracts;

/// <summary>How a viewer gets a title from a provider.</summary>
public enum AccessType
{
    Subscription,
    Free,
    Ads,
    Rent,
    Buy,
}

/// <summary>Whether a start date was published by the provider or is the date we first observed the offer.</summary>
public enum AvailableFromKind
{
    Published,
    FirstObserved,
}

/// <summary>Whether a leaving date was announced (confirmed) or is our estimate (predicted).</summary>
public enum LeavingKind
{
    Confirmed,
    Predicted,
}

public enum AvailabilityChangeType
{
    Added,
    Leaving,
}

/// <summary>
/// What kind of date a change's <c>effectiveDate</c> is: <see cref="Published"/> / <see cref="FirstObserved"/>
/// for additions, <see cref="Confirmed"/> / <see cref="Predicted"/> for departures.
/// </summary>
public enum ChangeDateKind
{
    Published,
    FirstObserved,
    Confirmed,
    Predicted,
}

public enum VideoQuality
{
    Sd,
    Hd,
    Uhd,
}
