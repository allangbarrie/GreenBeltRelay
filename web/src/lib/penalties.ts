import type { Schema } from '../api/client'

export type Penalties = Schema<'PenaltiesDto'>

/** What the API uses for a new event; shown until the event has loaded. */
export const DEFAULT_PENALTIES: Penalties = { earlyStartSeconds: 1, didNotFinishSeconds: 2, noRunnerSeconds: 3 }

/** An event's penalties, or the defaults while it loads. */
export const penaltiesOf = (event: { penalties: Penalties } | undefined): Penalties => event?.penalties ?? DEFAULT_PENALTIES

/** "+ 1 second", "+ 20 seconds": how a penalty reads after "the cutoff". */
export const plusSeconds = (seconds: number) => `+ ${seconds} second${seconds === 1 ? '' : 's'}`
