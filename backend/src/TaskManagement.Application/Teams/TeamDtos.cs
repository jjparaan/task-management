namespace TaskManagement.Application.Teams;

public record PersonDto(string Id, string Name, bool IsActive);

public record TeamDto(Guid Id, string Name, bool IsArchived, List<PersonDto> Leads, List<PersonDto> Members);

/// <summary>An active account that can be put in a team, with the team it is a member of now (if any).</summary>
public record PersonOptionDto(string Id, string Name, string Username, Guid? TeamId, string? TeamName);

public record TeamsResponse(List<TeamDto> Teams, List<PersonOptionDto> People);

/// <param name="Confirm">Go ahead although later assignments of people who move or leave are removed.</param>
public record SaveTeamRequest(string? Name, List<string>? LeadIds, List<string>? MemberIds, bool Confirm = false);
