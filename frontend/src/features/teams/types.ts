export interface Person {
  id: string
  name: string
  isActive: boolean
}

export interface Team {
  id: string
  name: string
  isArchived: boolean
  leads: Person[]
  members: Person[]
}

/** An active account that can be put in a team, with the team it is a member of now. */
export interface PersonOption {
  id: string
  name: string
  username: string
  teamId: string | null
  teamName: string | null
}

export interface TeamsData {
  teams: Team[]
  people: PersonOption[]
}

export interface SaveTeamInput {
  name: string
  leadIds: string[]
  memberIds: string[]
  /** Go ahead although later assignments of people who move or leave are removed. */
  confirm: boolean
}
