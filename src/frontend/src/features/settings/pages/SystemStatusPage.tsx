import { useQuery } from '@tanstack/react-query';
import {
  Activity,
  ArrowUpRight,
  CheckCircle2,
  CircleAlert,
  Database,
  RefreshCw,
  Server,
  ShieldCheck,
} from 'lucide-react';
import { getSystemStatus } from '../api/system-status';
import { describeApiError } from '../../../lib/http/client';

export function SystemStatusPage() {
  const status = useQuery({
    queryKey: ['system', 'status'],
    queryFn: ({ signal }) => getSystemStatus(signal),
    refetchInterval: 30000,
    retry: 1,
  });
  const ready = status.data?.databaseStatus === 'ready';
  return (
    <>
      <div className="page-heading">
        <div>
          <p className="eyebrow">YOUR BUSINESS, CONNECTED</p>
          <h1>Workspace status</h1>
          <p className="subtitle">A clear view of your workspace’s essential services.</p>
        </div>
        <button
          className="button status-refresh"
          onClick={() => void status.refetch()}
          disabled={status.isFetching}
        >
          <RefreshCw size={16} className={status.isFetching ? 'spin' : ''} />
          Refresh status
        </button>
      </div>
      <section className="welcome-panel" aria-label="Workspace overview">
        <div className="welcome-copy">
          <span className="panel-label">
            <Activity size={15} /> WORKSPACE OVERVIEW
          </span>
          <h2>
            The foundation for
            <br />
            your next chapter.
          </h2>
          <p>
            Your organization’s operations, brought together
            <br className="desktop-break" /> in one secure business workspace.
          </p>
        </div>
        <div className="welcome-symbol" aria-hidden="true">
          <span>BE</span>
          <i />
          <b />
        </div>
      </section>
      <div className="section-heading">
        <div>
          <h2>Service health</h2>
          <p>Live checks from the application server. Updates every 30 seconds.</p>
        </div>
        <span className="live-label">
          <i /> LIVE STATUS
        </span>
      </div>
      <div role="status" aria-live="polite" className="sr-only">
        {status.isPending
          ? 'Checking services'
          : status.isError
            ? 'Service check failed'
            : ready
              ? 'All essential services are ready'
              : 'Database requires attention'}
      </div>
      {status.isError && (
        <div role="alert" className="error-panel">
          <CircleAlert size={20} />
          <div>
            <strong>Unable to check service health</strong>
            <p>{describeApiError(status.error)}</p>
          </div>
        </div>
      )}
      <div className="service-grid">
        <ServiceCard
          icon={<Server size={21} />}
          title="Application server"
          detail="Your connection to the workspace"
          state={status.isPending ? 'checking' : status.isError ? 'unknown' : 'ready'}
        />
        <ServiceCard
          icon={<Database size={21} />}
          title="Database"
          detail="Persistent storage and schema readiness"
          state={
            status.isPending
              ? 'checking'
              : status.isError
                ? 'unknown'
                : ready
                  ? 'ready'
                  : 'unavailable'
          }
        />
      </div>
      <section className="details-panel" aria-labelledby="connection-details">
        <div className="details-title">
          <div className="icon-box">
            <ShieldCheck size={20} />
          </div>
          <div>
            <h2 id="connection-details">Connection details</h2>
            <p>Verified directly with the application.</p>
          </div>
        </div>
        <dl>
          <div>
            <dt>Product</dt>
            <dd>{status.data?.product ?? '—'}</dd>
          </div>
          <div>
            <dt>Application version</dt>
            <dd>{status.data?.version ?? '—'}</dd>
          </div>
          <div>
            <dt>Last checked</dt>
            <dd>
              {status.data
                ? new Intl.DateTimeFormat(undefined, {
                    dateStyle: 'medium',
                    timeStyle: 'medium',
                  }).format(new Date(status.data.checkedAt))
                : '—'}
            </dd>
          </div>
        </dl>
      </section>
      <div className="notice">
        <div className="notice-icon">
          <ArrowUpRight size={18} />
        </div>
        <p>
          <strong>Your workspace starts here.</strong> Business modules will become available as
          their secure workflows are completed.
        </p>
      </div>
    </>
  );
}

function ServiceCard({
  icon,
  title,
  detail,
  state,
}: {
  icon: React.ReactNode;
  title: string;
  detail: string;
  state: 'checking' | 'unknown' | 'ready' | 'unavailable';
}) {
  const labels = {
    checking: 'Checking…',
    unknown: 'Not verified',
    ready: 'Operational',
    unavailable: 'Needs attention',
  };
  return (
    <section className="service-card" aria-label={title}>
      <div className="service-card-top">
        <div className="icon-box">{icon}</div>
        <span className={`status-pill status-${state}`}>
          {state === 'ready' && <CheckCircle2 size={13} />}
          {labels[state]}
        </span>
      </div>
      <h3>{title}</h3>
      <p>{detail}</p>
      <div className="service-card-bottom">
        <span className={`status-dot dot-${state}`} />
        {state === 'ready'
          ? 'Connected and responding'
          : state === 'checking'
            ? 'Contacting the server'
            : state === 'unknown'
              ? 'No verified status available'
              : 'Check database configuration and migrations'}
      </div>
    </section>
  );
}
