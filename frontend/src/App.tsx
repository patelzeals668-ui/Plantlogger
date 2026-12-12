import { Suspense, lazy, useCallback, useEffect, useMemo, useRef, useState } from 'react'
import { BrowserRouter, NavLink, Navigate, Route, Routes, useLocation } from 'react-router-dom'
import {
  Activity, AlertCircle, ArrowDownToLine, ArrowRight, Bell, Boxes, Cable, Check, CheckCircle2,
  ChevronDown, CircleHelp, Clock3, Database, Download, Factory, FileDown, Filter, Gauge,
  LayoutDashboard, LoaderCircle, MoreHorizontal, Pause, Play, Plus, RefreshCw, Search,
  Settings, ShieldCheck, SlidersHorizontal, Thermometer, Trash2, Waves, X, Zap,
} from 'lucide-react'
import { zodResolver } from '@hookform/resolvers/zod'
import { useForm } from 'react-hook-form'
import { z } from 'zod'
import { desktopBridge, type ActivityItem, type HistoricalRow, type LiveData, type Mapping, type PlcConfig, type SystemStatus } from './api/desktopBridge'
import './App.css'

const TrendChart = lazy(() => import('./components/TrendChart'))

type ToastMessage = { id: number; text: string; kind: 'success' | 'error' }
type PageProps = { notify: (text: string, kind?: ToastMessage['kind']) => void }
type MappingDraft = Omit<Mapping, 'id' | 'parameterId' | 'notes' | 'hardwareVerified'> & { id?: string; parameterId?: string; notes?: string | null; hardwareVerified?: boolean }

const plcConfigurationSchema = z.object({
  id: z.string().optional(),
  name: z.string().trim().min(1, 'PLC name is required.'),
  manufacturer: z.string().trim().min(1, 'Manufacturer is required.'),
  model: z.string().trim().min(1, 'PLC model is required.'),
  ipAddress: z.string(),
  port: z.number().int().min(1, 'Port must be 1–65535.').max(65535, 'Port must be 1–65535.'),
  unitId: z.number().int().min(1, 'Unit ID must be 1–247.').max(247, 'Unit ID must be 1–247.'),
  connectionTimeoutMs: z.number().int().min(500).max(60000),
  requestTimeoutMs: z.number().int().min(200).max(60000),
  reconnectionIntervalMs: z.number().int().min(1000).max(300000),
  isSimulationMode: z.boolean(),
}).superRefine((value, context) => {
  if (!value.isSimulationMode && !isValidIp(value.ipAddress)) {
    context.addIssue({ code: 'custom', path: ['ipAddress'], message: 'Enter a valid IPv4 address.' })
  }
})

const routes = [
  { to: '/dashboard', label: 'Dashboard', icon: LayoutDashboard },
  { to: '/live', label: 'Live monitoring', icon: Activity },
  { to: '/history', label: 'Historical data', icon: Clock3 },
  { to: '/mappings', label: 'Register mapping', icon: Boxes },
]
const configRoutes = [
  { to: '/setup', label: 'Database connection', icon: Database },
  { to: '/plc', label: 'PLC configuration', icon: Cable },
  { to: '/settings', label: 'Settings', icon: Settings },
]

function App() {
  const [toasts, setToasts] = useState<ToastMessage[]>([])
  const nextToastId = useRef(0)
  const notify = useCallback((text: string, kind: ToastMessage['kind'] = 'success') => {
    const id = ++nextToastId.current
    setToasts((current) => [...current, { id, text, kind }])
    window.setTimeout(() => setToasts((current) => current.filter((toast) => toast.id !== id)), 4500)
  }, [])

  return (
    <BrowserRouter>
      <div className="app-shell">
        <Sidebar />
        <div className="workspace">
          <Header />
          <main className="page-content">
            <Routes>
              <Route path="/" element={<InitialRoute />} />
              <Route path="/dashboard" element={<DashboardPage notify={notify} />} />
              <Route path="/live" element={<LivePage notify={notify} />} />
              <Route path="/history" element={<HistoryPage notify={notify} />} />
              <Route path="/mappings" element={<MappingsPage notify={notify} />} />
              <Route path="/plc" element={<PlcPage notify={notify} />} />
              <Route path="/settings" element={<SettingsPage notify={notify} />} />
              <Route path="/setup" element={<SetupPage notify={notify} />} />
              <Route path="*" element={<Navigate to="/dashboard" replace />} />
            </Routes>
          </main>
        </div>
        <div className="toast-stack" aria-live="polite">
          {toasts.map((toast) => (
            <div className={`toast toast-${toast.kind}`} key={toast.id}>
              {toast.kind === 'success' ? <CheckCircle2 size={17} /> : <AlertCircle size={17} />}
              {toast.text}
              <button className="icon-button toast-close" aria-label="Dismiss notification" onClick={() => setToasts((items) => items.filter((item) => item.id !== toast.id))}><X size={15} /></button>
            </div>
          ))}
        </div>
      </div>
    </BrowserRouter>
  )
}

function Sidebar() {
  const location = useLocation()
  return (
    <aside className="sidebar">
      <div className="brand">
        <span className="brand-mark"><Factory size={21} strokeWidth={2.2} /></span>
        <span><strong>PlantLogger</strong><small>INDUSTRIAL MONITORING</small></span>
      </div>
      <div className="side-label">WORKSPACE</div>
      <nav className="nav-list" aria-label="Main navigation">
        {routes.map(({ to, label, icon: Icon }) => (
          <NavLink key={to} to={to} className={({ isActive }) => `nav-link${isActive ? ' active' : ''}`}>
            <Icon size={18} strokeWidth={1.8} /><span>{label}</span>
            {to === '/live' && <span className="nav-live-dot" />}
          </NavLink>
        ))}
      </nav>
      <div className="side-label config-label">CONFIGURATION</div>
      <nav className="nav-list" aria-label="Configuration">
        {configRoutes.map(({ to, label, icon: Icon }) => (
          <NavLink key={to} to={to} className={({ isActive }) => `nav-link${isActive ? ' active' : ''}`}>
            <Icon size={18} strokeWidth={1.8} /><span>{label}</span>
          </NavLink>
        ))}
      </nav>
      <div className="sidebar-bottom">
        <div className="sidebar-help"><span className="help-icon"><CircleHelp size={17} /></span><span><b>Need a hand?</b><small>View setup guidance</small></span><ArrowRight size={15} /></div>
        <div className="profile"><div className="avatar">OP</div><span><b>Plant operator</b><small>Local workstation</small></span><MoreHorizontal size={19} /></div>
      </div>
      {location.pathname === '/live' && <span className="sr-only">Live monitoring selected</span>}
    </aside>
  )
}

function InitialRoute() {
  const [destination, setDestination] = useState<string>()
  useEffect(() => {
    void desktopBridge.request<{ databaseConnected: boolean; databaseMigrated: boolean; setupComplete: boolean }>('GET_SETUP_STATUS')
      .then((status) => setDestination(
        status.databaseConnected && status.databaseMigrated && status.setupComplete ? '/dashboard' : '/setup',
      ))
      .catch(() => setDestination('/setup'))
  }, [])
  return destination ? <Navigate to={destination} replace /> : <LoadingState text="Checking PlantLogger setup…" />
}

function Header() {
  const location = useLocation()
  const [time, setTime] = useState(new Date())
  useEffect(() => {
    const timer = window.setInterval(() => setTime(new Date()), 1000)
    return () => window.clearInterval(timer)
  }, [])
  const currentLabel = [...routes, ...configRoutes].find((item) => item.to === location.pathname)?.label ?? 'Dashboard'
  return (
    <header className="topbar">
      <div className="breadcrumb"><span>PlantLogger</span><span className="crumb-slash">/</span><strong>{currentLabel}</strong></div>
      <div className="topbar-right">
        <div className="top-clock"><span>{time.toLocaleDateString(undefined, { weekday: 'short', month: 'short', day: 'numeric' })}</span><b>{time.toLocaleTimeString(undefined, { hour: '2-digit', minute: '2-digit', second: '2-digit' })}</b></div>
        <span className="top-divider" />
        <button className="icon-button notification-button" aria-label="Notifications"><Bell size={19} /><i /></button>
        <div className="top-avatar">OP</div>
      </div>
    </header>
  )
}

function PageTitle({ eyebrow, title, description, actions }: { eyebrow?: string; title: string; description?: string; actions?: React.ReactNode }) {
  return <div className="page-title-row"><div>{eyebrow && <div className="eyebrow">{eyebrow}</div>}<h1>{title}</h1>{description && <p className="page-description">{description}</p>}</div>{actions && <div className="page-actions">{actions}</div>}</div>
}

function StatusPill({ state, label }: { state?: string | boolean | null; label?: string }) {
  const normal = typeof state === 'boolean' ? state : /^(connected|running|good|ready|simulated)$/i.test(state ?? '')
  const text = label ?? (typeof state === 'boolean' ? (state ? 'Connected' : 'Not connected') : state ?? 'Unknown')
  return <span className={`status-pill ${normal ? 'status-good' : 'status-muted'}`}><i />{text}</span>
}

function ConnectionBanner({ status, simulation }: { status?: SystemStatus; simulation?: boolean }) {
  const connected = /connected/i.test(status?.plcState ?? '')
  return <div className={`connection-banner ${simulation ? 'simulation-banner' : ''}`}>
    <div className={`connection-icon ${connected ? 'connected' : ''}`}><Cable size={17} /></div>
    <div className="connection-copy"><strong>{simulation ? 'Simulation mode is active' : connected ? 'PLC connected' : 'PLC is not connected'}</strong><span>{simulation ? 'Readings are simulated and clearly identified.' : status?.plcName ? `${status.plcName} · Configure a Modbus connection to begin collecting data.` : 'Configure a PLC and verify its register map before collecting data.'}</span></div>
    <StatusPill state={simulation ? 'Simulated' : status?.plcState} />
  </div>
}

function MetricCard({ title, unit, value, quality, updated, icon: Icon, tone }: { title: string; unit: string; value?: number | null; quality?: string; updated?: string | null; icon: typeof Gauge; tone: string }) {
  const good = /good|simulated/i.test(quality ?? '')
  return <article className="metric-card">
    <div className="metric-top"><span className={`metric-icon ${tone}`}><Icon size={19} /></span><span className={`quality ${good ? 'quality-good' : 'quality-empty'}`}><i />{quality ?? 'Awaiting data'}</span></div>
    <div className="metric-label">{title}</div>
    <div className="metric-value">{value == null ? <span className="metric-dash">—</span> : Number(value).toLocaleString(undefined, { maximumFractionDigits: 2 })}<small>{unit}</small></div>
    <div className="metric-footer"><span>{updated ? `Updated ${formatTime(updated)}` : 'No readings recorded'}</span><span className="mini-spark" aria-hidden="true"><i /><i /><i /><i /><i /><i /><i /></span></div>
  </article>
}

function DashboardPage({ notify }: PageProps) {
  const [summary, setSummary] = useState<{ system?: SystemStatus; metrics?: LiveData['metrics']; trend?: { timestampUtc: string; value: number | null }[]; recentActivity?: ActivityItem[] }>()
  const [loading, setLoading] = useState(true)
  const load = useCallback(async () => {
    setLoading(true)
    try { setSummary(await desktopBridge.request('GET_DASHBOARD_SUMMARY')); }
    catch (error) { notify(errorMessage(error), 'error') }
    finally { setLoading(false) }
  }, [notify])
  useEffect(() => { void load() }, [load])
  const metrics = summary?.metrics ?? []
  const byName = (name: string) => metrics.find((metric) => `${metric.name} ${metric.displayName}`.toLowerCase().includes(name.toLowerCase()))
  const activity = summary?.recentActivity ?? []
  const chartData = (summary?.trend ?? []).map((point) => ({ time: formatTime(point.timestampUtc), value: point.value }))
  const system = summary?.system
  const quickActions = [
    { to: '/plc', icon: Cable, title: 'Configure PLC', text: 'Set up your connection' },
    { to: '/mappings', icon: Boxes, title: 'Register mapping', text: 'Verify process addresses' },
    { to: '/live', icon: Activity, title: 'Live monitoring', text: 'View current readings' },
    { to: '/history', icon: Clock3, title: 'Historical data', text: 'Search stored readings' },
  ]
  return <>
    <PageTitle eyebrow="OVERVIEW" title="Dashboard" description="Operational overview of your data acquisition system." actions={<><span className="last-updated"><Clock3 size={15} />{system?.lastSuccessfulCollectionUtc ? `Last collection ${formatTime(system.lastSuccessfulCollectionUtc)}` : 'Waiting for first collection'}</span><Button variant="secondary" icon={<RefreshCw size={15} />} onClick={() => void load()}>Refresh</Button></>} />
    {system?.isSimulationMode && <div className="simulation-ribbon"><Zap size={15} /> SIMULATION MODE <span>All simulated readings are labelled and kept separate from PLC data.</span></div>}
    <ConnectionBanner status={system} simulation={system?.isSimulationMode} />
    <div className="section-heading"><div><h2>Process overview</h2><p>Latest values from configured PLC parameters</p></div><NavLink className="text-link" to="/live">Live monitoring <ArrowRight size={15} /></NavLink></div>
    <div className="metric-grid">
      <MetricCard title="Temperature" unit="°C" value={byName('temperature')?.value} quality={byName('temperature')?.quality} updated={byName('temperature')?.lastUpdateUtc} icon={Thermometer} tone="tone-orange" />
      <MetricCard title="Pressure" unit="bar" value={byName('pressure')?.value} quality={byName('pressure')?.quality} updated={byName('pressure')?.lastUpdateUtc} icon={Gauge} tone="tone-blue" />
      <MetricCard title="Flow rate" unit="L/min" value={byName('flow')?.value} quality={byName('flow')?.quality} updated={byName('flow')?.lastUpdateUtc} icon={Waves} tone="tone-teal" />
      <MetricCard title="Motor speed" unit="RPM" value={byName('motor')?.value} quality={byName('motor')?.quality} updated={byName('motor')?.lastUpdateUtc} icon={Activity} tone="tone-purple" />
    </div>
    <div className="dashboard-grid">
      <section className="panel trend-panel">
        <div className="panel-heading"><div><h2>Process trends</h2><p>Latest temperature trend · last hour</p></div><span className="select-small"><span>Temperature</span><ChevronDown size={14} /></span></div>
        {chartData.length ? <div className="chart-wrap"><Suspense fallback={<LoadingState text="Loading chart…" />}><TrendChart points={chartData} /></Suspense></div> : <EmptyState title={loading ? 'Loading trend data' : 'No trend data yet'} description={loading ? 'Fetching recorded readings.' : 'Once verified PLC readings are collected, they will appear here.'} compact />}
        <div className="chart-legend"><span><i className="legend-blue" />Temperature <b>°C</b></span><span className="chart-source">{system?.isSimulationMode ? 'Simulated source' : 'PLC source'}</span></div>
      </section>
      <section className="panel activity-panel">
        <div className="panel-heading"><div><h2>Recent activity</h2><p>System and collection events</p></div><NavLink to="/settings" className="icon-button"><MoreHorizontal size={19} /></NavLink></div>
        {activity.length ? <div className="activity-list">{activity.slice(0, 5).map((item, index) => <ActivityRow key={`${item.timestampUtc}-${index}`} item={item} />)}</div> : <EmptyState title={loading ? 'Loading activity' : 'No recent activity'} description={loading ? 'Checking system events.' : 'System events will be recorded here.'} compact />}
      </section>
    </div>
    <section className="quick-section"><div className="section-heading"><div><h2>Quick actions</h2><p>Common configuration and monitoring tasks</p></div></div><div className="quick-grid">{quickActions.map(({ to, icon: Icon, title, text }) => <NavLink to={to} className="quick-card" key={to}><span className="quick-icon"><Icon size={18} /></span><span><b>{title}</b><small>{text}</small></span><ArrowRight size={16} className="quick-arrow" /></NavLink>)}</div></section>
  </>
}

function ActivityRow({ item }: { item: ActivityItem }) {
  const isError = /error|fail/i.test(`${item.level} ${item.eventType}`)
  return <div className="activity-row"><span className={`activity-marker ${isError ? 'activity-error' : ''}`}>{isError ? <AlertCircle size={14} /> : <Check size={14} />}</span><span className="activity-copy"><b>{item.eventType.replaceAll('_', ' ')}</b><small>{item.message}</small></span><time>{formatTime(item.timestampUtc)}</time></div>
}

function LivePage({ notify }: PageProps) {
  const [live, setLive] = useState<LiveData>()
  const [status, setStatus] = useState<SystemStatus>()
  const [loading, setLoading] = useState(true)
  const load = useCallback(async () => {
    try {
      const [data, system] = await Promise.all([desktopBridge.request<LiveData>('GET_LIVE_DATA'), desktopBridge.request<SystemStatus>('GET_SYSTEM_STATUS')])
      setLive(data); setStatus(system)
    } catch (error) { notify(errorMessage(error), 'error') }
    finally { setLoading(false) }
  }, [notify])
  useEffect(() => {
    void load()
    return desktopBridge.onEvent<LiveData>('LIVE_DATA_UPDATED', (data) => setLive(data))
  }, [load])
  const metrics = live?.metrics ?? []
  return <>
    <PageTitle eyebrow="MONITORING" title="Live monitoring" description="Current process values reported by the acquisition service." actions={<Button variant="secondary" icon={<RefreshCw size={15} />} onClick={() => { setLoading(true); void desktopBridge.request<LiveData>('REFRESH_LIVE_DATA').then(setLive).catch((error) => notify(errorMessage(error), 'error')).finally(() => setLoading(false)) }}>Refresh readings</Button>} />
    {live?.isSimulationMode && <div className="simulation-ribbon"><Zap size={15} /> SIMULATION MODE <span>Values shown are generated by the simulator, not the physical PLC.</span></div>}
    <ConnectionBanner status={status} simulation={live?.isSimulationMode} />
    <div className="live-summary"><div><span className="summary-dot" /><b>{live?.plcState ?? 'Disconnected'}</b><small>Communication state</small></div><div><Clock3 size={17} /><b>{status?.lastSuccessfulCollectionUtc ? formatDateTime(status.lastSuccessfulCollectionUtc) : '—'}</b><small>Last successful collection</small></div><div><Database size={17} /><b>{status?.databaseConnected ? 'Connected' : 'Not connected'}</b><small>SQL Server status</small></div></div>
    <div className="section-heading"><div><h2>Configured parameters</h2><p>Readings are updated by the desktop collection service</p></div><span className="muted-caption">{metrics.length} parameters</span></div>
    {loading && !metrics.length ? <LoadingState text="Loading live readings…" /> : metrics.length ? <div className="metric-grid live-metric-grid">{metrics.map((metric, i) => <MetricCard key={metric.parameterId} title={metric.displayName || metric.name} unit={metric.unit} value={metric.value} quality={metric.quality} updated={metric.lastUpdateUtc} icon={[Thermometer, Gauge, Waves, Activity][i % 4]} tone={['tone-orange', 'tone-blue', 'tone-teal', 'tone-purple'][i % 4]} />)}</div> : <EmptyState title="Awaiting verified PLC data" description="No process readings are available. Configure the PLC, verify the register addresses, then start data logging." action={<NavLink className="button button-primary" to="/plc">Configure PLC</NavLink>} />}
    <section className="panel live-trend"><div className="panel-heading"><div><h2>Historical trend window</h2><p>Recent stored values for the selected process signal</p></div><span className="select-small">Last 60 minutes <ChevronDown size={14} /></span></div><EmptyState title="Trend appears after collection" description="Stored values will be charted once a configured parameter has successful readings." compact /></section>
  </>
}

function PlcPage({ notify }: PageProps) {
  const [config, setConfig] = useState<PlcConfig>({ name: 'Production PLC', manufacturer: 'Siemens', model: 'S7-1200', ipAddress: '', port: 502, unitId: 1, connectionTimeoutMs: 3000, requestTimeoutMs: 3000, reconnectionIntervalMs: 5000, isSimulationMode: false })
  const [busy, setBusy] = useState(false)
  const [result, setResult] = useState<{ success: boolean; message: string }>()
  const [connection, setConnection] = useState<SystemStatus>()
  const { register, handleSubmit, reset, watch, setValue, formState: { errors } } = useForm<PlcConfig>({
    resolver: zodResolver(plcConfigurationSchema),
    defaultValues: config,
  })
  const simulationMode = watch('isSimulationMode')
  useEffect(() => {
    void Promise.all([desktopBridge.request<PlcConfig | null>('GET_PLC_CONFIGURATION'), desktopBridge.request<SystemStatus>('GET_SYSTEM_STATUS')]).then(([saved, system]) => { if (saved) { setConfig(saved); reset(saved) } setConnection(system) }).catch((error) => notify(errorMessage(error), 'error'))
  }, [notify, reset])
  const save = handleSubmit(async (validated) => {
    setBusy(true)
    try { const saved = await desktopBridge.request<PlcConfig>('SAVE_PLC_CONFIGURATION', validated); setConfig(saved); reset(saved); notify('PLC configuration saved.'); }
    catch (error) { notify(errorMessage(error), 'error') }
    finally { setBusy(false) }
  })
  const test = async () => {
    setBusy(true); setResult(undefined)
    try { const tested = await desktopBridge.request<{ success: boolean; message: string }>('TEST_PLC_CONNECTION'); setResult(tested); if (tested.success) notify(tested.message); else notify(tested.message, 'error') }
    catch (error) { const message = errorMessage(error); setResult({ success: false, message }); notify(message, 'error') }
    finally { setBusy(false) }
  }
  const connect = async () => {
    setBusy(true)
    try { await desktopBridge.request(connection?.plcState === 'Connected' ? 'DISCONNECT_PLC' : 'CONNECT_PLC'); setConnection(await desktopBridge.request<SystemStatus>('GET_SYSTEM_STATUS')); notify(connection?.plcState === 'Connected' ? 'PLC disconnected.' : 'PLC connection requested.') }
    catch (error) { notify(errorMessage(error), 'error') }
    finally { setBusy(false) }
  }
  return <>
    <PageTitle eyebrow="CONFIGURATION" title="PLC configuration" description="Set up the Modbus TCP connection to your Siemens S7-1200." actions={<StatusPill state={connection?.plcState} />} />
    <div className="config-layout">
      <section className="panel form-panel">
        <div className="panel-heading"><div><h2>Connection settings</h2><p>Communication parameters for the selected PLC</p></div><span className="protocol-chip">MODBUS TCP</span></div>
        <form onSubmit={(event) => void save(event)} noValidate>
        <div className="form-grid">
          <Field label="PLC name" error={errors.name?.message}><input {...register('name')} placeholder="e.g. Production PLC" /></Field>
          <Field label="Manufacturer" error={errors.manufacturer?.message}><input {...register('manufacturer')} /></Field>
          <Field label="PLC model" error={errors.model?.message}><input {...register('model')} /></Field>
          <Field label="IP address" hint="Use the address assigned by your PLC programmer" error={errors.ipAddress?.message}><input {...register('ipAddress')} placeholder="192.168.1.10" disabled={simulationMode} /></Field>
          <Field label="Port" error={errors.port?.message}><input type="number" min={1} max={65535} {...register('port', { valueAsNumber: true })} /></Field>
          <Field label="Unit ID" error={errors.unitId?.message}><input type="number" min={1} max={247} {...register('unitId', { valueAsNumber: true })} /></Field>
          <Field label="Connection timeout (ms)" error={errors.connectionTimeoutMs?.message}><input type="number" min={500} max={60000} {...register('connectionTimeoutMs', { valueAsNumber: true })} /></Field>
          <Field label="Request timeout (ms)" error={errors.requestTimeoutMs?.message}><input type="number" min={200} max={60000} {...register('requestTimeoutMs', { valueAsNumber: true })} /></Field>
          <Field label="Reconnection interval (ms)" error={errors.reconnectionIntervalMs?.message}><input type="number" min={1000} max={300000} {...register('reconnectionIntervalMs', { valueAsNumber: true })} /></Field>
        </div>
        <div className="form-note"><ShieldCheck size={17} /><span>PlantLogger only reads PLC data. No write operations are supported.</span></div>
        {result && <div className={`inline-result ${result.success ? 'result-success' : 'result-error'}`}><span>{result.success ? <CheckCircle2 size={17} /> : <AlertCircle size={17} />}</span><span><b>{result.success ? 'Modbus test succeeded' : 'Modbus test failed'}</b><small>{result.message}</small></span></div>}
        <div className="form-actions"><Button type="button" variant="secondary" onClick={() => void test()} disabled={busy} icon={busy ? <LoaderCircle size={15} className="spin" /> : <Zap size={15} />}>Test connection</Button><Button type="button" variant="secondary" onClick={() => void connect()} disabled={busy}>{connection?.plcState === 'Connected' ? 'Disconnect' : 'Connect'}</Button><Button type="submit" disabled={busy} icon={<Check size={15} />}>Save configuration</Button></div>
        </form>
      </section>
      <aside className="panel side-info-panel">
        <div className="info-icon"><Cable size={20} /></div><h3>Before you connect</h3><p>Your S7-1200 must have a Modbus TCP server configured and accessible from this PC.</p>
        <ul className="check-list"><li><CheckCircle2 size={16} />PLC IP and network route are known</li><li><CheckCircle2 size={16} />Modbus server is enabled in TIA Portal</li><li><CheckCircle2 size={16} />Read register addresses are confirmed</li></ul>
        <div className="warning-note"><AlertCircle size={16} /><span>Default port and unit ID are examples. Verify them with your PLC programmer.</span></div>
        <NavLink to="/mappings" className="text-link">Configure register mapping <ArrowRight size={15} /></NavLink>
      </aside>
    </div>
    <section className="panel simulation-control"><span className="simulation-icon"><Zap size={18} /></span><div><b>Development simulation mode</b><small>Use a deterministic simulated PLC for UI and workflow testing. Simulated readings are labelled and isolated from real PLC readings.</small></div><label className="switch"><input type="checkbox" checked={Boolean(simulationMode)} onChange={async (e) => { const enabled = e.target.checked; try { await desktopBridge.request('SET_SIMULATION_MODE', { enabled }); setValue('isSimulationMode', enabled); setConfig((current) => ({ ...current, isSimulationMode: enabled })); notify(enabled ? 'Simulation mode enabled.' : 'Simulation mode disabled.') } catch (error) { notify(errorMessage(error), 'error') } }} /><span /></label></section>
  </>
}

const blankMapping = (plcId = ''): MappingDraft => ({ id: undefined, plcId, parameterId: undefined, parameterName: '', displayName: '', unit: '', functionCode: 'ReadHoldingRegisters', registerAddress: 0, addressConvention: 'ProtocolZeroBased', dataType: 'Float32', wordOrder: 'HighLow', byteOrder: 'BigEndian', scalingFactor: 1, offset: 0, isEnabled: true, hardwareVerified: false, notes: '' })
function MappingsPage({ notify }: PageProps) {
  const [mappings, setMappings] = useState<Mapping[]>([])
  const [search, setSearch] = useState('')
  const [enabledOnly, setEnabledOnly] = useState(false)
  const [editing, setEditing] = useState<MappingDraft | null>(null)
  const [busy, setBusy] = useState(false)
  const [testResults, setTestResults] = useState<Record<string, string>>({})
  const reload = useCallback(async () => {
    try { setMappings(await desktopBridge.request<Mapping[]>('GET_REGISTER_MAPPINGS', { enabledOnly: false, search: '' })) }
    catch (error) { notify(errorMessage(error), 'error') }
  }, [notify])
  useEffect(() => { void reload() }, [reload])
  const filtered = useMemo(() => mappings.filter((mapping) => (!enabledOnly || mapping.isEnabled) && `${mapping.parameterName} ${mapping.displayName} ${mapping.registerAddress}`.toLowerCase().includes(search.toLowerCase())), [mappings, enabledOnly, search])
  const save = async (event: React.FormEvent) => {
    event.preventDefault()
    if (!editing) return
    if (!editing.parameterName.trim() || !editing.displayName.trim() || !editing.unit.trim()) { notify('Name, display name, and unit are required.', 'error'); return }
    if (Number(editing.registerAddress) < 0 || Number(editing.registerAddress) > 65535) { notify('Register address must be between 0 and 65535.', 'error'); return }
    setBusy(true)
    try {
      const saved = await desktopBridge.request<Mapping>('SAVE_REGISTER_MAPPING', { ...editing, registerAddress: Number(editing.registerAddress), scalingFactor: Number(editing.scalingFactor), offset: Number(editing.offset) })
      setMappings((items) => editing.id ? items.map((item) => item.id === saved.id ? saved : item) : [...items, saved])
      setEditing(null); notify('Register mapping saved.')
    } catch (error) { notify(errorMessage(error), 'error') }
    finally { setBusy(false) }
  }
  const remove = async (id: string) => {
    if (!window.confirm('Delete this register mapping? This does not delete historical readings.')) return
    try { await desktopBridge.request('DELETE_REGISTER_MAPPING', { id }); setMappings((items) => items.filter((item) => item.id !== id)); notify('Mapping deleted.') }
    catch (error) { notify(errorMessage(error), 'error') }
  }
  const test = async (mapping: Mapping) => {
    setTestResults((current) => ({ ...current, [mapping.id]: 'Testing…' }))
    try { const result = await desktopBridge.request<{ success: boolean; value?: number; message: string }>('TEST_REGISTER_READ', { id: mapping.id }); setTestResults((current) => ({ ...current, [mapping.id]: result.success ? `Read OK · ${result.value ?? 'valid'}` : result.message })); await reload() }
    catch (error) { setTestResults((current) => ({ ...current, [mapping.id]: errorMessage(error) })) }
  }
  const toggle = async (mapping: Mapping) => {
    try { await desktopBridge.request('SET_REGISTER_ENABLED', { id: mapping.id, enabled: !mapping.isEnabled }); setMappings((items) => items.map((item) => item.id === mapping.id ? { ...item, isEnabled: !item.isEnabled } : item)); }
    catch (error) { notify(errorMessage(error), 'error') }
  }
  return <>
    <PageTitle eyebrow="CONFIGURATION" title="Register mapping" description="Define how Modbus registers are read and decoded into process values." actions={<Button icon={<Plus size={16} />} onClick={() => setEditing(blankMapping(mappings[0]?.plcId ?? ''))}>Add mapping</Button>} />
    <div className="mapping-warning"><AlertCircle size={17} /><span><b>Hardware addresses are unverified.</b> Example parameter addresses are not assumed. Confirm addresses and data layout with the PLC programmer, then test each mapping.</span></div>
    <section className="panel mapping-panel">
      <div className="table-toolbar"><div className="search-field"><Search size={16} /><input value={search} onChange={(e) => setSearch(e.target.value)} placeholder="Search parameter or address…" /></div><label className="check-filter"><input type="checkbox" checked={enabledOnly} onChange={(e) => setEnabledOnly(e.target.checked)} />Enabled only</label><Button variant="secondary" icon={<RefreshCw size={15} />} onClick={() => void reload()}>Refresh</Button></div>
      <div className="table-scroll"><table className="data-table"><thead><tr><th>Parameter</th><th>Function</th><th>Register address</th><th>Data type</th><th>Scaling</th><th>Hardware test</th><th>Enabled</th><th /></tr></thead><tbody>
        {filtered.map((mapping) => <tr key={mapping.id}><td><b>{mapping.displayName || mapping.parameterName}</b><small className="cell-sub">{mapping.parameterName} · {mapping.unit}</small></td><td><span className="code-chip">{functionLabel(mapping.functionCode)}</span></td><td><b>{mapping.registerAddress}</b><small className="cell-sub">{mapping.addressConvention === 'ModbusReference' ? '1-based reference' : 'zero-based offset'}</small></td><td>{mapping.dataType}<small className="cell-sub">{mapping.wordOrder} words · {mapping.byteOrder} bytes</small></td><td>{mapping.scalingFactor} × raw <small className="cell-sub">+ {mapping.offset}</small></td><td>{mapping.hardwareVerified ? <span className="verified"><CheckCircle2 size={14} />Verified</span> : <Button variant="quiet" onClick={() => void test(mapping)} icon={<Zap size={14} />}>Test read</Button>}{testResults[mapping.id] && <small className="cell-sub test-output">{testResults[mapping.id]}</small>}</td><td><label className="switch switch-small"><input type="checkbox" checked={mapping.isEnabled} onChange={() => void toggle(mapping)} aria-label={`Enable ${mapping.displayName}`} /><span /></label></td><td><div className="row-actions"><button className="icon-button" aria-label={`Edit ${mapping.displayName}`} onClick={() => setEditing({ ...mapping, id: mapping.id })}><SlidersHorizontal size={16} /></button><button className="icon-button danger-hover" aria-label={`Delete ${mapping.displayName}`} onClick={() => void remove(mapping.id)}><Trash2 size={16} /></button></div></td></tr>)}
      </tbody></table></div>
      {!filtered.length && <EmptyState title={mappings.length ? 'No matching mappings' : 'No register mappings configured'} description={mappings.length ? 'Try another search or clear the enabled-only filter.' : 'Add parameter definitions only after confirming the PLC addresses and data representation.'} action={!mappings.length ? <Button icon={<Plus size={15} />} onClick={() => setEditing(blankMapping())}>Add first mapping</Button> : undefined} />}
      <div className="table-footer"><span>{filtered.length} mapping{filtered.length === 1 ? '' : 's'}</span><span><span className="legend-warning-dot" /> Hardware verification required</span></div>
    </section>
    {editing && <div className="modal-backdrop" role="presentation" onMouseDown={(e) => { if (e.target === e.currentTarget) setEditing(null) }}><section className="modal" role="dialog" aria-modal="true" aria-labelledby="mapping-modal-title"><div className="modal-heading"><div><h2 id="mapping-modal-title">{editing.id ? 'Edit mapping' : 'New register mapping'}</h2><p>Configure a parameter and its Modbus decoding rules.</p></div><button className="icon-button" aria-label="Close dialog" onClick={() => setEditing(null)}><X size={18} /></button></div><form onSubmit={(e) => void save(e)}><div className="form-grid modal-grid">
      <Field label="Parameter name"><input value={editing.parameterName} onChange={(e) => setEditing({ ...editing, parameterName: e.target.value })} required placeholder="e.g. temperature" /></Field><Field label="Display name"><input value={editing.displayName} onChange={(e) => setEditing({ ...editing, displayName: e.target.value })} required placeholder="e.g. Temperature" /></Field>
      <Field label="Function code"><select value={editing.functionCode} onChange={(e) => setEditing({ ...editing, functionCode: e.target.value })}><option value="ReadHoldingRegisters">03 · Holding registers</option><option value="ReadInputRegisters">04 · Input registers</option></select></Field><Field label="Register address" hint="Choose reference or protocol offset explicitly"><input type="number" min={0} max={65535} value={editing.registerAddress} onChange={(e) => setEditing({ ...editing, registerAddress: Number(e.target.value) })} required /></Field>
      <Field label="Address convention"><select value={editing.addressConvention} onChange={(e) => setEditing({ ...editing, addressConvention: e.target.value })}><option value="ProtocolZeroBased">Zero-based protocol offset</option><option value="ModbusReference">One-based Modbus reference (e.g. 40001)</option></select></Field><Field label="Data type"><select value={editing.dataType} onChange={(e) => setEditing({ ...editing, dataType: e.target.value })}>{['Int16','UInt16','Int32','UInt32','Float32','Int64','UInt64','Float64','Boolean'].map((type) => <option key={type}>{type}</option>)}</select></Field>
      <Field label="Word order"><select value={editing.wordOrder} onChange={(e) => setEditing({ ...editing, wordOrder: e.target.value })}><option value="HighLow">High word first</option><option value="LowHigh">Low word first</option></select></Field><Field label="Byte order"><select value={editing.byteOrder} onChange={(e) => setEditing({ ...editing, byteOrder: e.target.value })}><option value="BigEndian">Big endian</option><option value="LittleEndian">Little endian</option></select></Field>
      <Field label="Scaling factor"><input type="number" step="any" value={editing.scalingFactor} onChange={(e) => setEditing({ ...editing, scalingFactor: Number(e.target.value) })} required /></Field><Field label="Offset"><input type="number" step="any" value={editing.offset} onChange={(e) => setEditing({ ...editing, offset: Number(e.target.value) })} required /></Field><Field label="Engineering unit"><input value={editing.unit} onChange={(e) => setEditing({ ...editing, unit: e.target.value })} required placeholder="°C, bar, L/min" /></Field><Field label="Notes"><input value={editing.notes ?? ''} onChange={(e) => setEditing({ ...editing, notes: e.target.value })} placeholder="Optional notes" /></Field>
    </div><label className="modal-enabled"><input type="checkbox" checked={editing.isEnabled} onChange={(e) => setEditing({ ...editing, isEnabled: e.target.checked })} />Enable this mapping for collection</label><div className="modal-footer"><Button variant="secondary" type="button" onClick={() => setEditing(null)}>Cancel</Button><Button type="submit" disabled={busy}>{busy ? 'Saving…' : 'Save mapping'}</Button></div></form></section></div>}
  </>
}

function HistoryPage({ notify }: PageProps) {
  const start = new Date(Date.now() - 24 * 60 * 60 * 1000)
  const [from, setFrom] = useState(toLocalDateTime(start))
  const [to, setTo] = useState(toLocalDateTime(new Date()))
  const [rows, setRows] = useState<HistoricalRow[]>([])
  const [total, setTotal] = useState(0)
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(50)
  const [loading, setLoading] = useState(false)
  const [hasSearched, setHasSearched] = useState(false)
  const [mappings, setMappings] = useState<Mapping[]>([])
  const [parameterIds, setParameterIds] = useState<string[]>([])
  const [quality, setQuality] = useState('')
  const pageCount = Math.max(1, Math.ceil(total / pageSize))
  useEffect(() => {
    void desktopBridge.request<Mapping[]>('GET_REGISTER_MAPPINGS', { enabledOnly: false, search: '' })
      .then(setMappings)
      .catch((error) => notify(errorMessage(error), 'error'))
  }, [notify])
  const query = useCallback(async (nextPage = 1) => {
    const fromDate = new Date(from), toDate = new Date(to)
    if (Number.isNaN(fromDate.getTime()) || Number.isNaN(toDate.getTime()) || fromDate >= toDate) { notify('Select a valid start and end time. Start must be earlier than end.', 'error'); return }
    setLoading(true); setHasSearched(true)
    try { const result = await desktopBridge.request<{ rows: HistoricalRow[]; totalRecords: number; page: number; pageSize: number }>('GET_HISTORICAL_DATA', { fromUtc: fromDate.toISOString(), toUtc: toDate.toISOString(), parameterIds: parameterIds.length ? parameterIds : null, quality: quality || null, page: nextPage, pageSize, sortBy: 'timestampUtc', sortDescending: true }); setRows(result.rows); setTotal(result.totalRecords); setPage(result.page) }
    catch (error) { notify(errorMessage(error), 'error') }
    finally { setLoading(false) }
  }, [from, to, pageSize, parameterIds, quality, notify])
  const exportReport = async (operation: 'EXPORT_EXCEL' | 'EXPORT_CSV') => {
    try { const result = await desktopBridge.request<{ success: boolean; message: string }>(operation, { fromUtc: new Date(from).toISOString(), toUtc: new Date(to).toISOString(), parameterIds: parameterIds.length ? parameterIds : null }); notify(result.message, result.success ? 'success' : 'error') }
    catch (error) { notify(errorMessage(error), 'error') }
  }
  const columns = useMemo(() => [...new Set(rows.flatMap((row) => Object.keys(row.values ?? {})))], [rows])
  return <>
    <PageTitle eyebrow="ANALYTICS" title="Historical data" description="Search, review, and export stored process readings." actions={<><Button variant="secondary" icon={<FileDown size={15} />} onClick={() => void exportReport('EXPORT_CSV')}>Export CSV</Button><Button variant="secondary" icon={<Download size={15} />} onClick={() => void exportReport('EXPORT_EXCEL')}>Export Excel</Button></>} />
    <section className="panel filter-panel"><div className="filter-heading"><span className="filter-title-icon"><Filter size={17} /></span><div><h2>Filters</h2><p>Choose the date range and optional reading filters</p></div></div><div className="filter-controls history-filters"><Field label="From date & time"><input type="datetime-local" value={from} onChange={(e) => setFrom(e.target.value)} /></Field><Field label="To date & time"><input type="datetime-local" value={to} onChange={(e) => setTo(e.target.value)} /></Field><Field label="Parameter"><select value={parameterIds[0] ?? ''} onChange={(e) => setParameterIds(e.target.value ? [e.target.value] : [])}><option value="">All parameters</option>{mappings.map((mapping) => <option key={mapping.parameterId} value={mapping.parameterId}>{mapping.displayName || mapping.parameterName}</option>)}</select></Field><Field label="Quality"><select value={quality} onChange={(e) => setQuality(e.target.value)}><option value="">All quality states</option>{['Good','Uncertain','Bad','Stale','CommunicationFailure','NotConfigured','Simulated'].map((value) => <option key={value} value={value}>{value.replace(/([a-z])([A-Z])/g, '$1 $2')}</option>)}</select></Field><Field label="Page size"><select value={pageSize} onChange={(e) => setPageSize(Number(e.target.value))}><option value={25}>25 rows</option><option value={50}>50 rows</option><option value={100}>100 rows</option><option value={250}>250 rows</option></select></Field><Button onClick={() => void query(1)} disabled={loading} icon={loading ? <LoaderCircle size={15} className="spin" /> : <Search size={15} />}>Search</Button><Button variant="quiet" onClick={() => { setFrom(toLocalDateTime(start)); setTo(toLocalDateTime(new Date())); setParameterIds([]); setQuality(''); setRows([]); setTotal(0); setHasSearched(false) }}>Reset</Button></div></section>
    <section className="panel historical-panel"><div className="panel-heading"><div><h2>Readings</h2><p>{hasSearched ? `${total.toLocaleString()} records found` : 'Apply filters to search stored data'}</p></div><span className="muted-caption">UTC timestamps</span></div>
      {loading ? <LoadingState text="Searching historical readings…" /> : rows.length ? <><div className="table-scroll"><table className="data-table history-table"><thead><tr><th>Timestamp (UTC)</th>{columns.map((column) => <th key={column}>{column}</th>)}<th>Quality</th></tr></thead><tbody>{rows.map((row, i) => <tr key={`${row.collectionBatchId}-${i}`}><td>{formatDateTime(row.timestampUtc)}</td>{columns.map((column) => <td key={column}>{row.values[column] == null ? '—' : Number(row.values[column]).toLocaleString(undefined, { maximumFractionDigits: 4 })}</td>)}<td>{Object.values(row.qualities ?? {}).some((quality) => /bad|stale|error/i.test(quality)) ? <StatusPill state="Bad" /> : <StatusPill state="Good" />}</td></tr>)}</tbody></table></div><div className="table-footer"><span>{total.toLocaleString()} total records · Page {page} of {pageCount}</span><div className="pagination"><Button variant="secondary" disabled={page <= 1} onClick={() => void query(page - 1)}>Previous</Button><Button variant="secondary" disabled={page >= pageCount} onClick={() => void query(page + 1)}>Next</Button></div></div></> : <EmptyState title={hasSearched ? 'No readings found' : 'Search your process history'} description={hasSearched ? 'No stored readings matched this date range. Try adjusting the filters.' : 'Select a date and time range, then search to view paginated process readings.'} compact />}
    </section>
    <div className="footnote"><ShieldCheck size={15} />Historical values are queried from the configured database; only the current page is loaded.</div>
  </>
}

function SettingsPage({ notify }: PageProps) {
  const [settings, setSettings] = useState<{ logging: { intervalSeconds: number; autoStartLogging: boolean; state: string; lastSuccessfulCollectionUtc?: string; consecutiveFailureCount: number; retentionDays: number; backupLocation?: string }; database: { serverInstance: string; databaseName: string; authenticationMode: string; username?: string; hasPassword: boolean; isConnected: boolean }; isSimulationMode: boolean }>()
  const [logs, setLogs] = useState<ActivityItem[]>([])
  const [busy, setBusy] = useState(false)
  const reload = useCallback(async () => {
    try { const result = await desktopBridge.request<typeof settings>('GET_APPLICATION_SETTINGS'); setSettings(result); const logResult = await desktopBridge.request<{ items: ActivityItem[] }>('GET_APPLICATION_LOGS', { page: 1, pageSize: 20 }); setLogs(logResult.items ?? []) }
    catch (error) { notify(errorMessage(error), 'error') }
  }, [notify])
  useEffect(() => { void reload() }, [reload])
  const save = async () => {
    if (!settings) return
    setBusy(true)
    try { await desktopBridge.request('SAVE_APPLICATION_SETTINGS', { intervalSeconds: Number(settings.logging.intervalSeconds), autoStartLogging: settings.logging.autoStartLogging, retentionDays: Number(settings.logging.retentionDays), backupLocation: settings.logging.backupLocation }); notify('Settings saved.') }
    catch (error) { notify(errorMessage(error), 'error') }
    finally { setBusy(false) }
  }
  const invoke = async (operation: string, payload?: object) => {
    setBusy(true)
    try { const result = await desktopBridge.request<{ message?: string; success?: boolean }>(operation, payload); notify(result?.message ?? 'Action completed.', result?.success === false ? 'error' : 'success'); await reload() }
    catch (error) { notify(errorMessage(error), 'error') }
    finally { setBusy(false) }
  }
  if (!settings) return <><PageTitle eyebrow="SYSTEM" title="Settings" description="Manage database, data collection, storage, and diagnostics." /><EmptyState title="Settings unavailable" description="Connect to the desktop backend and configure a database to manage application settings." action={<Button variant="secondary" icon={<RefreshCw size={15} />} onClick={() => void reload()}>Try again</Button>} /></>
  return <>
    <PageTitle eyebrow="SYSTEM" title="Settings" description="Manage database, data collection, storage, and diagnostics." actions={<Button onClick={() => void save()} disabled={busy} icon={<Check size={15} />}>Save settings</Button>} />
    <div className="settings-layout">
      <section className="panel settings-card"><div className="settings-title"><span className="setting-icon setting-blue"><Database size={18} /></span><div><h2>Database connection</h2><p>SQL Server configuration</p></div><StatusPill state={settings.database.isConnected} /></div><div className="settings-fields"><Field label="SQL Server instance"><input value={settings.database.serverInstance} readOnly /></Field><Field label="Database name"><input value={settings.database.databaseName} readOnly /></Field><Field label="Authentication"><input value={settings.database.authenticationMode} readOnly /></Field><Field label="Password"><input type="password" value={settings.database.hasPassword ? 'stored-securely' : ''} placeholder="Not configured" readOnly /></Field></div><div className="setting-actions"><NavLink to="/setup" className="button button-secondary">Configure database</NavLink><Button variant="secondary" onClick={() => void invoke('TEST_DATABASE_CONNECTION')}>Test connection</Button></div><div className="security-hint"><ShieldCheck size={15} />Credentials are protected using Windows DPAPI and are never shown in logs.</div></section>
      <section className="panel settings-card"><div className="settings-title"><span className="setting-icon setting-green"><Activity size={18} /></span><div><h2>Data logging</h2><p>Background collection schedule</p></div><StatusPill state={settings.logging.state} /></div><div className="settings-fields"><Field label="Logging interval (seconds)"><input type="number" min={5} max={3600} value={settings.logging.intervalSeconds} onChange={(e) => setSettings({ ...settings, logging: { ...settings.logging, intervalSeconds: Number(e.target.value) } })} /></Field><Field label="Data retention (days)"><input type="number" min={1} max={3650} value={settings.logging.retentionDays} onChange={(e) => setSettings({ ...settings, logging: { ...settings.logging, retentionDays: Number(e.target.value) } })} /></Field></div><label className="setting-checkbox"><input type="checkbox" checked={settings.logging.autoStartLogging} onChange={(e) => setSettings({ ...settings, logging: { ...settings.logging, autoStartLogging: e.target.checked } })} />Start logging automatically when PlantLogger opens</label><div className="setting-actions"><Button variant={settings.logging.state === 'Running' ? 'secondary' : 'primary'} icon={settings.logging.state === 'Running' ? <Pause size={15} /> : <Play size={15} />} onClick={() => void invoke(settings.logging.state === 'Running' ? 'STOP_LOGGING' : 'START_LOGGING')}>{settings.logging.state === 'Running' ? 'Stop logger' : 'Start logger'}</Button><span className="failure-count">{settings.logging.consecutiveFailureCount} consecutive failures</span></div><div className="security-hint"><Clock3 size={15} />Last successful collection: {settings.logging.lastSuccessfulCollectionUtc ? formatDateTime(settings.logging.lastSuccessfulCollectionUtc) : 'Not yet collected'}</div></section>
      <section className="panel settings-card"><div className="settings-title"><span className="setting-icon setting-orange"><Boxes size={18} /></span><div><h2>Data management</h2><p>Database backup and restore</p></div></div><p className="settings-explainer">Backups contain process records, settings, and configuration. Store them in an access-controlled location.</p><div className="settings-fields"><Field label="Backup location"><input value={settings.logging.backupLocation ?? ''} onChange={(e) => setSettings({ ...settings, logging: { ...settings.logging, backupLocation: e.target.value } })} placeholder="Choose location during backup" /></Field></div><div className="setting-actions"><Button variant="secondary" icon={<ArrowDownToLine size={15} />} onClick={() => void invoke('BACKUP_DATABASE')}>Back up database</Button><Button variant="secondary" onClick={() => { if (window.confirm('Restore replaces the current database contents. Continue only after verifying your backup and stopping the logger.')) void invoke('RESTORE_DATABASE') }}>Restore database</Button></div></section>
      <section className="panel settings-card diagnostics-card"><div className="settings-title"><span className="setting-icon setting-purple"><SlidersHorizontal size={18} /></span><div><h2>Diagnostics</h2><p>Recent application and communication events</p></div><Button variant="quiet" onClick={() => void reload()}>Refresh logs</Button></div><div className="diagnostics-meta"><span>PlantLogger desktop</span><b>Version 1.0.0</b><Button variant="secondary" icon={<Download size={14} />} onClick={() => void invoke('GET_APPLICATION_LOGS', { page: 1, pageSize: 500 })}>Refresh log list</Button></div><div className="log-list">{logs.length ? logs.slice(0, 8).map((log, i) => <ActivityRow item={log} key={`${log.timestampUtc}-${i}`} />) : <p className="empty-logs">Application log events will appear here once connected.</p>}</div><div className="simulation-note"><Zap size={15} />{settings.isSimulationMode ? 'Simulation mode is active.' : 'Connected to PLC mode. Simulation is currently disabled.'}</div></section>
    </div>
  </>
}

function SetupPage({ notify }: PageProps) {
  const [values, setValues] = useState({ serverInstance: '.\\SQLEXPRESS', databaseName: 'PlantLogger', authenticationMode: 'WindowsIntegrated', username: '', password: '' })
  const [savedDatabase, setSavedDatabase] = useState<{ serverInstance: string; databaseName: string; authenticationMode: string; username?: string; hasPassword: boolean }>()
  const [busy, setBusy] = useState(false)
  const [tested, setTested] = useState<{ success: boolean; message: string }>()
  const [step, setStep] = useState<'database' | 'complete'>('database')
  const [setup, setSetup] = useState<{ databaseConfigured: boolean; databaseConnected: boolean; databaseMigrated: boolean; plcConfigured: boolean; setupComplete: boolean; databaseError?: string | null }>()
  useEffect(() => {
    void Promise.allSettled([
      desktopBridge.request<NonNullable<typeof setup>>('GET_SETUP_STATUS'),
      desktopBridge.request<{ serverInstance: string; databaseName: string; authenticationMode: string; username?: string; hasPassword: boolean } | null>('GET_DATABASE_SETTINGS'),
    ]).then(([statusResult, databaseResult]) => {
      const loadErrors: string[] = []
      if (statusResult.status === 'fulfilled') {
        const status = statusResult.value
        setSetup(status)
        if (status.databaseConnected && status.databaseMigrated) setStep('complete')
      } else {
        const message = errorMessage(statusResult.reason)
        setSetup({ databaseConfigured: false, databaseConnected: false, databaseMigrated: false, plcConfigured: false, setupComplete: false, databaseError: message })
        loadErrors.push(message)
      }

      if (databaseResult.status === 'fulfilled') {
        const database = databaseResult.value
        if (database) {
          setSavedDatabase(database)
          setValues((current) => ({ ...current, ...database, password: '' }))
        }
      } else {
        loadErrors.push(errorMessage(databaseResult.reason))
      }
      if (loadErrors.length) notify([...new Set(loadErrors)].join(' '), 'error')
    })
  }, [notify])
  const canKeepSavedPassword = Boolean(
    savedDatabase?.hasPassword &&
    values.authenticationMode === savedDatabase.authenticationMode &&
    values.serverInstance === savedDatabase.serverInstance &&
    values.databaseName === savedDatabase.databaseName &&
    values.username === savedDatabase.username,
  )
  const test = async () => {
    if (!values.serverInstance.trim() || !values.databaseName.trim()) { notify('Server instance and database name are required.', 'error'); return }
    setBusy(true); setTested(undefined)
    try {
      const result = await desktopBridge.request<{ success: boolean; message: string }>('TEST_DATABASE_CONNECTION', { ...values })
      setTested(result)
    } catch (error) { setTested({ success: false, message: errorMessage(error) }) }
    finally { setBusy(false) }
  }
  const save = async () => {
    if (!values.serverInstance.trim() || !values.databaseName.trim()) { notify('Server instance and database name are required.', 'error'); return }
    if (values.authenticationMode === 'SqlAuthentication' && (!values.username.trim() || (!values.password && !canKeepSavedPassword))) { notify('Username and password are required for SQL authentication.', 'error'); return }
    setBusy(true)
    try {
      await desktopBridge.request('SAVE_DATABASE_SETTINGS', { ...values, migrate: true })
      const status = await desktopBridge.request<NonNullable<typeof setup>>('GET_SETUP_STATUS')
      setSetup(status); setStep('complete'); setTested(undefined); setValues((current) => ({ ...current, password: '' }))
      setSavedDatabase({
        serverInstance: values.serverInstance,
        databaseName: values.databaseName,
        authenticationMode: values.authenticationMode,
        username: values.username,
        hasPassword: values.authenticationMode === 'SqlAuthentication' && (Boolean(values.password) || canKeepSavedPassword),
      })
      notify('Database connected and schema is up to date.')
    } catch (error) { notify(errorMessage(error), 'error') }
    finally { setBusy(false) }
  }
  const complete = async () => {
    setBusy(true)
    try {
      if (!setup?.setupComplete) {
        await desktopBridge.request('COMPLETE_SETUP')
        notify('Initial setup completed.')
      }
      window.location.assign('/dashboard')
    }
    catch (error) { notify(errorMessage(error), 'error') }
    finally { setBusy(false) }
  }
  return <>
    <PageTitle eyebrow={setup?.setupComplete ? 'DATABASE CONFIGURATION' : 'FIRST-RUN SETUP'} title="Connect PlantLogger" description="Configure the local database before using monitoring and history features." />
    <div className="setup-progress"><span className={step === 'database' ? 'step-active' : 'step-done'}><i>{step === 'database' ? '1' : <Check size={12} />}</i>Database</span><b /><span className={step === 'complete' ? 'step-active' : ''}><i>2</i>Finish setup</span></div>
    <div className="setup-layout">
      {step === 'database' ? <section className="panel form-panel setup-panel"><div className="panel-heading"><div><h2>SQL Server connection</h2><p>PlantLogger will run versioned EF Core migrations after a successful connection test.</p></div><Database size={19} className="setup-db-icon" /></div>
      {setup?.databaseError && <div className="inline-result result-error"><span><AlertCircle size={17} /></span><span><b>Database needs attention</b><small>{setup.databaseError}</small></span></div>}
      <div className="form-grid">
        <Field label="SQL Server instance" hint="Use the actual instance name installed on this PC"><input value={values.serverInstance} onChange={(e) => setValues({ ...values, serverInstance: e.target.value })} placeholder="COMPUTER\\SQLEXPRESS" required /></Field>
        <Field label="Database name"><input value={values.databaseName} onChange={(e) => setValues({ ...values, databaseName: e.target.value })} required /></Field>
        <Field label="Authentication mode"><select value={values.authenticationMode} onChange={(e) => setValues({ ...values, authenticationMode: e.target.value })}><option value="WindowsIntegrated">Windows integrated (recommended)</option><option value="SqlAuthentication">SQL Server authentication</option></select></Field>
        {values.authenticationMode === 'SqlAuthentication' && <><Field label="Username"><input value={values.username} onChange={(e) => setValues({ ...values, username: e.target.value })} autoComplete="username" required /></Field><Field label="Password"><input type="password" value={values.password} onChange={(e) => setValues({ ...values, password: e.target.value })} autoComplete="new-password" placeholder={canKeepSavedPassword ? 'Leave blank to keep saved password' : undefined} required={!canKeepSavedPassword} /></Field></>}
      </div>
      <div className="setup-guidance"><ShieldCheck size={16} /><span><b>Credentials are protected.</b> SQL credentials are stored with Windows DPAPI for the current Windows user. The password is not displayed after saving.</span></div>
      {tested && <div className={`inline-result ${tested.success ? 'result-success' : 'result-error'}`}><span>{tested.success ? <CheckCircle2 size={17} /> : <AlertCircle size={17} />}</span><span><b>{tested.success ? 'Database connection successful' : 'Database connection failed'}</b><small>{tested.message}</small></span></div>}
      <div className="form-actions"><Button variant="secondary" disabled={busy} onClick={() => void test()} icon={<Zap size={15} />}>Test connection</Button><Button disabled={busy} onClick={() => void save()} icon={busy ? <LoaderCircle size={15} className="spin" /> : <ArrowRight size={15} />}>Connect and prepare database</Button></div></section> :
      <section className="panel setup-complete"><span className="setup-complete-icon"><CheckCircle2 size={27} /></span><h2>Database is ready</h2><p>The SQL Server connection is configured and the database schema has been migrated. Seeded process parameters still need verified PLC addresses before hardware use.</p><div className="setup-status-row"><span>SQL Server</span><StatusPill state={setup?.databaseConnected} label={setup?.databaseConnected ? 'Connected' : 'Not connected'} /></div><div className="setup-status-row"><span>Schema</span><StatusPill state={setup?.databaseMigrated} label={setup?.databaseMigrated ? 'Up to date' : 'Needs migration'} /></div><div className="setup-status-row"><span>PLC configuration</span><StatusPill state={setup?.plcConfigured} label={setup?.plcConfigured ? 'Configured' : 'Not configured'} /></div><div className="setup-complete-actions"><Button variant="secondary" onClick={() => setStep('database')}>Edit database</Button><Button variant="secondary" onClick={() => window.location.assign('/plc')}>Configure PLC</Button><Button onClick={() => void complete()}>{setup?.setupComplete ? 'Return to dashboard' : 'Finish setup'}</Button></div></section>}
      <aside className="panel side-info-panel setup-side"><div className="info-icon"><ShieldCheck size={19} /></div><h3>First-run checklist</h3><ul className="setup-checks"><li className={setup?.databaseConfigured ? 'complete' : ''}><i>{setup?.databaseConfigured ? <Check size={12} /> : '1'}</i><span><b>Connect SQL Server</b><small>Store and query process records locally.</small></span></li><li className={setup?.databaseMigrated ? 'complete' : ''}><i>{setup?.databaseMigrated ? <Check size={12} /> : '2'}</i><span><b>Prepare the database</b><small>Apply migrations and seed parameter definitions.</small></span></li><li className={setup?.plcConfigured ? 'complete' : ''}><i>{setup?.plcConfigured ? <Check size={12} /> : '3'}</i><span><b>Configure and verify the PLC</b><small>Confirm S7-1200 Modbus configuration and register addresses.</small></span></li></ul><div className="warning-note"><AlertCircle size={15} /><span>SQL Server Express must be installed and reachable. Instance names differ between PCs; do not assume SQLEXPRESS.</span></div></aside>
    </div>
  </>
}

function Field({ label, hint, error, children }: { label: string; hint?: string; error?: string; children: React.ReactNode }) {
  return <label className="field"><span>{label}</span>{children}{error ? <small className="field-error" role="alert">{error}</small> : hint && <small>{hint}</small>}</label>
}
function Button({ children, variant = 'primary', icon, disabled, onClick, type = 'button' }: { children: React.ReactNode; variant?: 'primary' | 'secondary' | 'quiet'; icon?: React.ReactNode; disabled?: boolean; onClick?: () => void; type?: 'button' | 'submit' }) {
  return <button type={type} className={`button button-${variant}`} disabled={disabled} onClick={onClick}>{icon}{children}</button>
}
function EmptyState({ title, description, action, compact = false }: { title: string; description: string; action?: React.ReactNode; compact?: boolean }) {
  return <div className={`empty-state${compact ? ' empty-compact' : ''}`}><span className="empty-icon"><Activity size={20} /></span><b>{title}</b><p>{description}</p>{action}</div>
}
function LoadingState({ text }: { text: string }) { return <div className="loading-state"><LoaderCircle size={19} className="spin" />{text}</div> }

function formatTime(value?: string | null) { if (!value) return '—'; const date = new Date(value); return Number.isNaN(date.getTime()) ? '—' : date.toLocaleTimeString(undefined, { hour: '2-digit', minute: '2-digit' }) }
function formatDateTime(value?: string | null) { if (!value) return '—'; const date = new Date(value); return Number.isNaN(date.getTime()) ? '—' : date.toLocaleString(undefined, { dateStyle: 'medium', timeStyle: 'short' }) }
function toLocalDateTime(date: Date) { const offset = date.getTimezoneOffset(); return new Date(date.getTime() - offset * 60000).toISOString().slice(0, 16) }
function isValidIp(value: string) { const parts = value.trim().split('.'); return parts.length === 4 && parts.every((part) => /^\d{1,3}$/.test(part) && Number(part) <= 255) }
function functionLabel(value: string) { return value.includes('04') || value.toLowerCase().includes('input') ? '04 · Input' : '03 · Holding' }
function errorMessage(error: unknown) { return error instanceof Error ? error.message : 'The requested action could not be completed.' }

export default App
