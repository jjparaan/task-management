namespace TaskManagement.Domain.Teams;

/// <summary>A group of members with one calendar. A team is archived, never deleted, so its past days stay readable.</summary>
public class Team
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";

    /// <summary>Upper-invariant copy of <see cref="Name"/>; carries the unique index so names are unique ignoring case.</summary>
    public string NormalizedName { get; set; } = "";

    public bool IsArchived { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public static string Normalize(string name) => name.ToUpperInvariant();
}

/// <summary>Someone who runs a team's calendar. A team can have several leads and a person can lead several teams.</summary>
public class TeamLead
{
    public Guid TeamId { get; set; }
    public string UserId { get; set; } = "";
}

/// <summary>Someone in a team's rotation. A person is in one team at a time, so <see cref="UserId"/> is the key.</summary>
public class TeamMember
{
    public string UserId { get; set; } = "";
    public Guid TeamId { get; set; }

    /// <summary>The Philippine day they joined this team; auto-assign does not make them catch up on earlier days.</summary>
    public DateOnly JoinedOn { get; set; }
}
