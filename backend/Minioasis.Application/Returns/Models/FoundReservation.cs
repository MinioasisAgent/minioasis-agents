namespace Minioasis.Application.Returns.Models;

/// <summary>
/// A reservation that the library system found when it returned the book (brief 008, part 3, rule 4).
/// </summary>
public sealed record FoundReservation
{
    private FoundReservation(bool setAside, ReturnPatron? reader, string? cause)
    {
        SetAside = setAside;
        Reader = reader;
        Cause = cause;
    }

    /// <summary>Whether the library system set the book aside for the reader.</summary>
    public bool SetAside
    {
        get;
    }

    /// <summary>The reader the book is set aside for; <c>null</c> when the answer names none, or it was not set aside.</summary>
    public ReturnPatron? Reader
    {
        get;
    }

    /// <summary>
    /// For a reservation that was not set aside: the library system's message and error code, for the log only. It
    /// holds no patron data.
    /// </summary>
    public string? Cause
    {
        get;
    }

    public static FoundReservation SetAsideFor(ReturnPatron? reader) => new(true, reader, null);

    public static FoundReservation NotSetAside(string cause)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(cause);
        return new FoundReservation(false, null, cause);
    }
}
