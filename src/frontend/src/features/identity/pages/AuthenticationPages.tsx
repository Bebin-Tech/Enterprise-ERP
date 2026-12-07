import { useEffect, useState } from 'react';
import { Link, Navigate, useNavigate, useParams } from 'react-router-dom';
import { useForm } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { z } from 'zod';
import { useAuth } from '../../../lib/auth/auth-context';
import { authError, command, signIn } from '../../../lib/auth/session';

const password = z
  .string()
  .min(12, 'Use at least 12 characters.')
  .max(128)
  .regex(/[A-Z]/, 'Include an uppercase letter.')
  .regex(/[a-z]/, 'Include a lowercase letter.')
  .regex(/[0-9]/, 'Include a number.')
  .regex(/[^a-zA-Z0-9]/, 'Include a symbol.');
const loginSchema = z.object({
  email: z.email(),
  password: z.string().min(1).max(128),
  mfaCode: z.string(),
  recoveryCode: z.string(),
});
const registerSchema = z.object({
  companyName: z.string().min(1).max(160),
  companySlug: z
    .string()
    .regex(/^[a-z0-9][a-z0-9-]{2,62}$/, 'Use 3–63 lowercase letters, numbers or hyphens.'),
  email: z.email(),
  password,
  currency: z.string().regex(/^[A-Z]{3}$/, 'Use a three-letter currency code.'),
  timeZone: z.string().min(1).max(100),
});

function AuthFrame({ title, children }: { title: string; children: React.ReactNode }) {
  return (
    <div className="auth-page">
      <Link className="auth-brand" to="/workspace/status">
        BEBIN <span>ENTERPRISE</span>
      </Link>
      <section className="auth-card">
        <p className="eyebrow">YOUR SECURE BUSINESS WORKSPACE</p>
        <h1>{title}</h1>
        {children}
      </section>
      <Link to="/workspace/status">View service status</Link>
    </div>
  );
}
export function LoginPage() {
  const auth = useAuth();
  const navigate = useNavigate();
  const [error, setError] = useState('');
  const form = useForm({
    resolver: zodResolver(loginSchema),
    defaultValues: { email: '', password: '', mfaCode: '', recoveryCode: '' },
  });
  if (auth.account) return <Navigate to="/account" replace />;
  return (
    <AuthFrame title="Welcome back">
      <p className="subtitle">Sign in with your verified account.</p>
      <form
        onSubmit={form.handleSubmit(async (values) => {
          setError('');
          try {
            await signIn(values);
            await auth.reload();
            navigate('/account');
          } catch (e) {
            setError(authError(e));
          }
        })}
      >
        <label>
          Email
          <input autoComplete="username" type="email" {...form.register('email')} />
        </label>
        <FieldError value={form.formState.errors.email?.message} />
        <label>
          Password
          <input autoComplete="current-password" type="password" {...form.register('password')} />
        </label>
        <FieldError value={form.formState.errors.password?.message} />
        <details>
          <summary>Use an authenticator or recovery code</summary>
          <label>
            Authenticator code
            <input inputMode="numeric" autoComplete="one-time-code" {...form.register('mfaCode')} />
          </label>
          <label>
            Recovery code
            <input autoComplete="off" {...form.register('recoveryCode')} />
          </label>
        </details>
        {error && (
          <p role="alert" className="form-error">
            {error}
          </p>
        )}
        <button className="button button-primary" disabled={form.formState.isSubmitting}>
          Sign in
        </button>
      </form>
      <div className="auth-links">
        <Link to="/auth/register">Register a company</Link>
        <Link to="/auth/forgot-password">Forgot password?</Link>
        <Link to="/auth/resend-verification">Resend verification</Link>
      </div>
    </AuthFrame>
  );
}
export function RegisterCompanyPage() {
  const [error, setError] = useState('');
  const [done, setDone] = useState(false);
  const form = useForm({
    resolver: zodResolver(registerSchema),
    defaultValues: {
      companyName: '',
      companySlug: '',
      email: '',
      password: '',
      currency: '',
      timeZone: Intl.DateTimeFormat().resolvedOptions().timeZone,
    },
  });
  return (
    <AuthFrame title="Register your company">
      {done ? (
        <p role="status">
          Check your email for verification. Your company also requires platform activation before
          access.
        </p>
      ) : (
        <form
          onSubmit={form.handleSubmit(async (values) => {
            setError('');
            try {
              await command('/auth/register-company', values);
              setDone(true);
            } catch (e) {
              setError(authError(e));
            }
          })}
        >
          <label>
            Company name
            <input {...form.register('companyName')} autoComplete="organization" />
          </label>
          <FieldError value={form.formState.errors.companyName?.message} />
          <label>
            Company identifier
            <input {...form.register('companySlug')} placeholder="your-company" />
          </label>
          <FieldError value={form.formState.errors.companySlug?.message} />
          <label>
            Administrator email
            <input type="email" autoComplete="email" {...form.register('email')} />
          </label>
          <FieldError value={form.formState.errors.email?.message} />
          <label>
            Password
            <input type="password" autoComplete="new-password" {...form.register('password')} />
          </label>
          <FieldError value={form.formState.errors.password?.message} />
          <p className="form-hint">
            12–128 characters with uppercase, lowercase, a number and a symbol.
          </p>
          <label>
            Functional currency
            <input placeholder="INR" maxLength={3} {...form.register('currency')} />
          </label>
          <FieldError value={form.formState.errors.currency?.message} />
          <label>
            Company timezone
            <input {...form.register('timeZone')} />
          </label>
          <FieldError value={form.formState.errors.timeZone?.message} />
          {error && (
            <p role="alert" className="form-error">
              {error}
            </p>
          )}
          <button className="button button-primary" disabled={form.formState.isSubmitting}>
            Create company account
          </button>
        </form>
      )}
      <div className="auth-links">
        <Link to="/auth/login">Back to sign in</Link>
      </div>
    </AuthFrame>
  );
}
export function AccountActionPage() {
  const { action } = useParams();
  const [fragment] = useState(() => new URLSearchParams(window.location.hash.slice(1)));
  useEffect(() => {
    window.history.replaceState(null, '', window.location.pathname);
  }, []);
  const [email, setEmail] = useState(fragment.get('email') ?? '');
  const [newPassword, setNewPassword] = useState('');
  const [error, setError] = useState('');
  const [message, setMessage] = useState('');
  const [busy, setBusy] = useState(false);
  const emailOnly = action === 'forgot-password' || action === 'resend-verification';
  if (!action || !['verify-email','forgot-password','reset-password','accept-invitation','resend-verification'].includes(action)) return <AuthFrame title="Page not found"><Link to="/auth/login">Back to sign in</Link></AuthFrame>;
  const title =
    action === 'resend-verification' ? 'Resend verification email' : action === 'verify-email'
      ? 'Verify your email'
      : action === 'forgot-password'
        ? 'Reset your password'
        : action === 'accept-invitation'
          ? 'Join your company'
          : 'Set a new password';
  return (
    <AuthFrame title={title}>
      <form
        onSubmit={async (event) => {
          event.preventDefault();
          setError('');
          setBusy(true);
          try {
            const token = fragment.get('token');
            if (!emailOnly && !token)
              throw new Error(
                'This link is missing its verification token. Open the complete link from your email.',
              );
            if (action === 'reset-password' || action === 'accept-invitation') {
              const result = password.safeParse(newPassword);
              if (!result.success) throw new Error(result.error.issues[0].message);
            }
            const body =
              action === 'verify-email'
                ? { email, token }
                : emailOnly
                  ? { email }
                  : action === 'accept-invitation'
                    ? { token, password: newPassword }
                    : { email, token, password: newPassword };
            const result = await command<{ message: string }>(`/auth/${action}`, body);
            setMessage(result.message);
          } catch (e) {
            setError(authError(e));
          } finally {
            setBusy(false);
          }
        }}
      >
        {action !== 'accept-invitation' && (
          <label>
            Email
            <input
              type="email"
              autoComplete="email"
              required
              value={email}
              onChange={(event) => setEmail(event.target.value)}
            />
          </label>
        )}
        {(action === 'reset-password' || action === 'accept-invitation') && (
          <label>
            {action === 'accept-invitation'
              ? 'Your existing password, or a new password for a new account'
              : 'New password'}
            <input
              type="password"
              autoComplete="new-password"
              required
              value={newPassword}
              onChange={(event) => setNewPassword(event.target.value)}
            />
          </label>
        )}
        {error && (
          <p role="alert" className="form-error">
            {error}
          </p>
        )}
        {message ? (
          <p role="status">{message}</p>
        ) : (
          <button className="button button-primary" disabled={busy}>
            {action === 'verify-email'
              ? 'Verify email'
              : emailOnly
                ? 'Send email'
                : action === 'accept-invitation'
                  ? 'Accept invitation'
                  : 'Update password'}
          </button>
        )}
      </form>
      <div className="auth-links">
        <Link to="/auth/login">Back to sign in</Link>
      </div>
    </AuthFrame>
  );
}
function FieldError({ value }: { value?: string }) {
  return value ? (
    <span className="form-error" role="alert">
      {value}
    </span>
  ) : null;
}
