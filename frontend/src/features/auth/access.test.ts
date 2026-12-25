import { describe, expect, it } from 'vitest'
import { allPermissions, defaultPermissions } from '@/shared/test/auth'
import { NO_ACCESS_PATH, canOpenPath, homePath, modulePaths } from './access'

describe('canOpenPath', () => {
  it.each([
    ['/calendar', ['calendar_view'], true],
    ['/calendar?team=t1&month=2027-01', ['calendar_view'], true],
    ['/calendar', ['teams'], false],
    ['/calendar', ['calendar_manage', 'all_teams'], false], // these widen the calendar; the page needs calendar_view
    ['/teams', ['teams'], true],
    ['/teams', ['all_teams'], false],
    ['/holidays', ['holidays'], true],
    ['/users', ['users'], true],
    ['/users', ['teams', 'holidays'], false],
    ['/system-config', ['system_config'], true],
    ['/system-config', ['users'], false],
    ['/roles', ['roles'], true],
    ['/roles/anything', ['roles'], true],
    ['/roles', ['system_config'], false],
    ['/audit', ['audit'], true],
    ['/audit', ['roles', 'users'], false],
    ['/calendars', ['calendar_view'], false],
    ['/', ['calendar_view'], false], // no page of its own, so there is nothing to go back to
    ['/login', ['roles'], false],
    ['/no-access', ['roles'], false],
  ] as const)('%s for %j -> %s', (path, permissions, expected) => {
    expect(canOpenPath(path, [...permissions])).toBe(expected)
  })

  it.each([
    ['SuperAdmin', ['/calendar', '/teams', '/holidays', '/users', '/system-config', '/roles', '/audit']],
    ['PM', ['/calendar', '/teams', '/holidays', '/users', '/audit']],
    ['Lead', ['/calendar']],
    ['Member', ['/calendar']],
  ])('lets a %s open only what they hold by default', (role, expected) => {
    expect(modulePaths.map((m) => m.path).filter((path) => canOpenPath(path, defaultPermissions[role]))).toEqual(expected)
  })
})

describe('homePath', () => {
  it.each([
    [['calendar_view', 'users'], '/calendar'],
    [['users', 'teams'], '/teams'], // menu order, not the order they are listed in
    [['audit', 'roles'], '/roles'],
    [['audit'], '/audit'],
    [['all_teams'], '/no-access'], // opens nothing by itself
    [[], '/no-access'],
  ] as const)('%j lands on %s', (permissions, expected) => {
    expect(homePath([...permissions])).toBe(expected)
  })

  it('sends everyone with the calendar there, and someone with nothing to the no-access page', () => {
    expect(homePath(allPermissions)).toBe('/calendar')
    expect(homePath([])).toBe(NO_ACCESS_PATH)
  })
})
