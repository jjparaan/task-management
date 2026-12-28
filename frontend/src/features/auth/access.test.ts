import { describe, expect, it } from 'vitest'
import { defaultPermissions } from '@/shared/test/auth'
import { canOpenPath, homePath, modulePaths } from './access'

describe('canOpenPath', () => {
  it.each([
    ['/scheduler', ['calendar_view'], true],
    ['/scheduler?team=t1&month=2027-01', ['calendar_view'], true],
    ['/scheduler', ['teams'], false],
    ['/scheduler', ['calendar_manage', 'all_teams'], false], // these widen the calendar; the page needs calendar_view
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
    ['/schedulers', ['calendar_view'], false],
    ['/', ['calendar_view'], false], // no page of its own, so there is nothing to go back to
    ['/login', ['roles'], false],
    ['/my-calendar', [], true], // everyone's own
  ] as const)('%s for %j -> %s', (path, permissions, expected) => {
    expect(canOpenPath(path, [...permissions])).toBe(expected)
  })

  it.each([
    ['SuperAdmin', ['/scheduler', '/my-calendar', '/teams', '/holidays', '/users', '/system-config', '/roles', '/audit']],
    ['PM', ['/scheduler', '/my-calendar', '/teams', '/holidays', '/users', '/audit']],
    ['Lead', ['/scheduler', '/my-calendar']],
    ['Member', ['/scheduler', '/my-calendar']],
  ])('lets a %s open only what they hold by default', (role, expected) => {
    expect(modulePaths.map((m) => m.path).filter((path) => canOpenPath(path, defaultPermissions[role]))).toEqual(expected)
  })
})

describe('homePath', () => {
  it.each([
    [['calendar_view', 'users'], '/scheduler'],
    [['audit', 'users', 'teams'], '/my-calendar'], // it comes before Administration
    [['all_teams'], '/my-calendar'],
    [[], '/my-calendar'],
  ] as const)('%j lands on %s', (permissions, expected) => {
    expect(homePath([...permissions])).toBe(expected)
  })
})
