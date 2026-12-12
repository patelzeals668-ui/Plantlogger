export type BridgeEnvelope<T = unknown> = {
  requestId: string
  success: boolean
  data?: T
  errorCode?: string | null
  errorMessage?: string | null
}

export type SystemStatus = {
  plcState: string
  databaseConnected: boolean
  loggerState: string
  lastSuccessfulCollectionUtc?: string | null
  isSimulationMode: boolean
  setupComplete: boolean
  applicationVersion: string
  plcName?: string | null
  lastError?: string | null
}

export type Metric = {
  parameterId: string
  name: string
  displayName: string
  unit: string
  value?: number | null
  quality: string
  lastUpdateUtc?: string | null
  dataSource: string
}

export type LiveData = {
  metrics: Metric[]
  plcState: string
  isSimulationMode: boolean
  timestampUtc: string
}

export type ActivityItem = {
  timestampUtc: string
  level: string
  category: string
  eventType: string
  message: string
}

export type Mapping = {
  id: string
  plcId: string
  parameterId: string
  parameterName: string
  displayName: string
  unit: string
  functionCode: string
  registerAddress: number
  addressConvention: string
  dataType: string
  wordOrder: string
  byteOrder: string
  scalingFactor: number
  offset: number
  isEnabled: boolean
  hardwareVerified: boolean
  notes?: string | null
}

export type PlcConfig = {
  id?: string
  name: string
  manufacturer: string
  model: string
  ipAddress: string
  port: number
  unitId: number
  connectionTimeoutMs: number
  requestTimeoutMs: number
  reconnectionIntervalMs: number
  isSimulationMode: boolean
}

export type HistoricalRow = {
  timestampUtc: string
  collectionBatchId: string
  values: Record<string, number | null>
  qualities: Record<string, string>
}

type PendingRequest = { resolve: (value: unknown) => void; reject: (reason: Error) => void; timeout: number }
type EventHandler = (payload: unknown) => void

class DesktopBridge {
  private readonly pending = new Map<string, PendingRequest>()
  private readonly handlers = new Map<string, Set<EventHandler>>()
  private listening = false

  async request<T>(operation: string, payload?: object): Promise<T> {
    const webview = window.chrome?.webview
    if (!webview) throw new Error('PlantLogger desktop services are unavailable. Open this screen from PlantLogger.exe.')
    this.ensureListener()
    const requestId = crypto.randomUUID()
    return new Promise<T>((resolve, reject) => {
      const timeout = window.setTimeout(() => {
        this.pending.delete(requestId)
        reject(new Error(`The ${operation.replaceAll('_', ' ').toLowerCase()} request timed out.`))
      }, 30000)
      this.pending.set(requestId, { resolve: (value) => resolve(value as T), reject, timeout })
      webview.postMessage(JSON.stringify({ requestId, operation, payload: payload ?? null }))
    })
  }

  onEvent<T>(eventType: string, handler: (payload: T) => void) {
    this.ensureListener()
    const listeners = this.handlers.get(eventType) ?? new Set<EventHandler>()
    listeners.add(handler as EventHandler)
    this.handlers.set(eventType, listeners)
    return () => {
      listeners.delete(handler as EventHandler)
      if (!listeners.size) this.handlers.delete(eventType)
    }
  }

  private ensureListener() {
    if (this.listening || !window.chrome?.webview) return
    window.chrome.webview.addEventListener('message', (event: MessageEvent<string | { type?: string; eventType?: string; payload?: unknown }>) => {
      let message: Record<string, unknown>
      try { message = typeof event.data === 'string' ? JSON.parse(event.data) as Record<string, unknown> : event.data as Record<string, unknown> }
      catch { return }
      if (message.type === 'event' && typeof message.eventType === 'string') {
        this.handlers.get(message.eventType)?.forEach((handler) => handler(message.payload))
        return
      }
      if (typeof message.requestId !== 'string') return
      const pending = this.pending.get(message.requestId)
      if (!pending) return
      window.clearTimeout(pending.timeout)
      this.pending.delete(message.requestId)
      if (message.success) pending.resolve(message.data)
      else pending.reject(new Error(typeof message.errorMessage === 'string' ? message.errorMessage : 'Desktop request failed.'))
    })
    this.listening = true
  }
}

declare global {
  interface Window {
    chrome?: {
      webview?: {
        postMessage: (message: string) => void
        addEventListener: (type: 'message', listener: (event: MessageEvent) => void) => void
      }
    }
  }
}

export const desktopBridge = new DesktopBridge()
