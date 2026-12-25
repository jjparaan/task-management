namespace TaskManagement.Application.Abstractions;

/// <summary>Typed, synchronous access to the built-in system settings (an in-memory snapshot).</summary>
public interface ISystemSettings
{
    /// <summary>A built-in integer setting; a missing or invalid stored value gives the built-in default.</summary>
    int GetInt(string name);

    /// <summary>A built-in decimal setting; a missing or invalid stored value gives the built-in default.</summary>
    decimal GetDecimal(string name);

    /// <summary>A built-in list-of-integers setting, ascending; a missing or invalid stored value gives the built-in default.</summary>
    IReadOnlyList<int> GetIntList(string name);

    /// <summary>A built-in text setting, possibly empty; a missing or over-long stored value gives the built-in default.</summary>
    string GetText(string name);

    /// <summary>Replaces the snapshot with what <paramref name="db"/> holds now. May throw.</summary>
    Task RefreshAsync(IAppDbContext db, CancellationToken cancellationToken = default);
}
