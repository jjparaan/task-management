import { api } from '@/shared/api/client'
import type { SaveTeamInput, Team, TeamsData } from './types'

export const TEAMS_KEY = ['admin', 'teams']

export const teamsApi = {
  teams: () => api<TeamsData>('/admin/teams'),
  save: (id: string | null, input: SaveTeamInput) =>
    id ? api<Team>(`/admin/teams/${id}`, { method: 'PUT', body: input }) : api<Team>('/admin/teams', { method: 'POST', body: input }),
  archive: (id: string) => api<Team>(`/admin/teams/${id}/archive`, { method: 'POST' }),
  restore: (id: string) => api<Team>(`/admin/teams/${id}/restore`, { method: 'POST' }),
}
