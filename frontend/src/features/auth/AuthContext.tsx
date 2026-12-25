import { useQueryClient } from '@tanstack/react-query'
import { createContext, useCallback, useContext, useEffect, useMemo, useState } from 'react'
import type { ReactNode } from 'react'
import { setUnauthorizedHandler, tokenStore } from '@/shared/api/client'
import { authApi } from './api'
import type { Me, PermissionKey } from './types'

interface AuthApi {
  user: Me | null
  loading: boolean
  login: (username: string, password: string) => Promise<Me>
  logout: () => void
  /** What the signed-in user's roles allow right now (empty when signed out). */
  permissions: PermissionKey[]
  can: (permission: PermissionKey) => boolean
  /** Re-reads the profile, so menus follow a change to the user's own role grants. Failures keep the current profile. */
  refreshUser: () => Promise<void>
}

const AuthContext = createContext<AuthApi | null>(null)

export function AuthProvider({ children }: { children: ReactNode }) {
  const queryClient = useQueryClient()
  const [user, setUser] = useState<Me | null>(null)
  const [loading, setLoading] = useState(() => tokenStore.get() !== null)

  useEffect(() => {
    let cancelled = false
    setUnauthorizedHandler(() => {
      setUser(null)
      queryClient.clear()
    })
    if (tokenStore.get()) {
      authApi.me()
        .then((me) => {
          if (!cancelled) setUser(me)
        })
        .catch(() => {
          // A 401 has already cleared the token; any other failure simply leaves the visitor signed out.
        })
        .finally(() => {
          if (!cancelled) setLoading(false)
        })
    }
    return () => {
      cancelled = true
      setUnauthorizedHandler(null)
    }
  }, [queryClient])

  const login = useCallback(async (username: string, password: string) => {
    const response = await authApi.login(username, password)
    tokenStore.set(response.accessToken)
    const me: Me = {
      id: response.id,
      username: response.username,
      fullName: response.fullName,
      roles: response.roles,
      permissions: response.permissions,
    }
    setUser(me)
    setLoading(false)
    return me
  }, [])

  const logout = useCallback(() => {
    tokenStore.clear()
    setUser(null)
    queryClient.clear()
  }, [queryClient])

  const permissions = useMemo(() => user?.permissions ?? [], [user])
  const can = useCallback((permission: PermissionKey) => permissions.includes(permission), [permissions])

  const refreshUser = useCallback(async () => {
    try {
      setUser(await authApi.me())
    } catch {
      // A 401 has already signed the user out; any other failure keeps what is on screen.
    }
  }, [])

  const value = useMemo(
    () => ({ user, loading, login, logout, permissions, can, refreshUser }),
    [user, loading, login, logout, permissions, can, refreshUser],
  )
  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}

export function useAuth(): AuthApi {
  const context = useContext(AuthContext)
  if (!context) throw new Error('useAuth must be used inside <AuthProvider>')
  return context
}
