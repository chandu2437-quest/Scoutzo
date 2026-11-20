"use client";

export default function Error({ error, retry }: { error: unknown; retry: () => void }) {
  const digest = error instanceof Error && "digest" in error ? String(error.digest) : undefined;
  return (
    <div className="mx-auto max-w-lg rounded-xl border border-border bg-surface p-6 text-center">
      <h2 className="text-lg font-semibold">Something went wrong</h2>
      <p className="mt-2 text-sm text-muted">
        We couldn&apos;t load this page. If you&apos;re running locally, check that the API is up on port 5080.
      </p>
      {digest && <p className="mt-2 font-mono text-xs text-muted">Ref: {digest}</p>}
      <button onClick={() => retry()} className="mt-4 rounded-lg bg-accent px-4 py-2 text-sm font-semibold text-accent-fg">
        Try again
      </button>
    </div>
  );
}
