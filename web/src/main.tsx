import { PersistQueryClientProvider } from '@tanstack/react-query-persist-client'
import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { RouterProvider } from 'react-router/dom'
import { persistOptions } from './api/persist'
import { queryClient } from './api/queryClient'
// Fonts are bundled with the app rather than loaded from Google Fonts, so a visit contacts no third party.
// Latin subsets only: the site is in English.
import '@fontsource/barlow/latin-400.css'
import '@fontsource/barlow/latin-600.css'
import '@fontsource/barlow-condensed/latin-500.css'
import '@fontsource/barlow-condensed/latin-600.css'
import '@fontsource/barlow-condensed/latin-700.css'
import './index.css'
import { startOnlineTracking } from './lib/online'
import { listenForInstallPrompt, registerServiceWorker } from './pwa'
import { router } from './router'

startOnlineTracking()
registerServiceWorker()
listenForInstallPrompt()

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    {/* Like QueryClientProvider, but first restores the results saved on this device, for use offline. */}
    <PersistQueryClientProvider client={queryClient} persistOptions={persistOptions}>
      <RouterProvider router={router} />
    </PersistQueryClientProvider>
  </StrictMode>,
)
