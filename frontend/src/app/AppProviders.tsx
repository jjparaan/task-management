import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { useState } from 'react'
import type { ReactNode } from 'react'
import { AuthProvider } from '@/features/auth'
import { AppToaster } from '@/shared/components/AppToaster'

function createQueryClient() {
  return new QueryClient({
    defaultOptions: {
      queries: {
        retry: import.meta.env.MODE === 'test' ? false : 1,
        refetchOnWindowFocus: false,
        staleTime: 15_000,
      },
      // Offline, a change fails at once. By default it would wait, unseen, and go out later.
      mutations: { networkMode: 'always' },
    },
  })
}

export function AppProviders({ children }: { children: ReactNode }) {
  const [queryClient] = useState(createQueryClient)
  return (
    <QueryClientProvider client={queryClient}>
      <AuthProvider>
        {children}
        <AppToaster />
      </AuthProvider>
    </QueryClientProvider>
  )
}
