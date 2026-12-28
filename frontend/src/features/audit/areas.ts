/** Areas the screen calls something else. The Scheduler was once named Calendar, and stored entries are never rewritten. */
const labels: Record<string, string> = { SignIn: 'Sign in', Calendar: 'Scheduler' }
export const areaLabel = (area: string): string => labels[area] ?? area
