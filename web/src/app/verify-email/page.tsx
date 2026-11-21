import type { Metadata } from "next";
import Link from "next/link";
import { Suspense } from "react";
import { AuthShell } from "@/components/auth-page";
import { ResendVerificationButton } from "@/components/email-forms";
import { getCurrentUser, sessionFetch } from "@/lib/api/session";

export const metadata: Metadata = { title: "Confirm your email", referrer: "no-referrer" };

export default function VerifyEmailPage(props: PageProps<"/verify-email">) {
  return (
    <AuthShell title="Confirm your email" subtitle="One click from the email you received.">
      <Suspense fallback={<p className="text-center text-sm text-muted">Confirming…</p>}>
        <Confirm searchParams={props.searchParams} />
      </Suspense>
    </AuthShell>
  );
}

/** Confirms on arrival: the link's only purpose is this, and confirming twice is harmless. */
async function Confirm({ searchParams }: { searchParams: Promise<Record<string, string | string[] | undefined>> }) {
  const { user, token } = await searchParams;
  const valid = typeof user === "string" && typeof token === "string" && user && token;
  const result = valid ? await sessionFetch("/api/auth/verify-email", { method: "POST", body: { userId: user, token } }) : null;

  if (result?.ok) {
    return (
      <div className="space-y-4 text-center text-sm" role="status">
        <p className="text-base font-medium">Your email is confirmed. Thanks!</p>
        <p className="text-muted">We&apos;ll use it for plan reminders and to help you back in if you forget your password.</p>
        <Link href="/" className="inline-block rounded-lg bg-accent px-4 py-2 font-semibold text-accent-fg hover:opacity-90">
          Find something to do
        </Link>
      </div>
    );
  }

  const signedIn = await getCurrentUser();
  return (
    <div className="space-y-3 text-sm" role="alert">
      <p>{result?.status === 429 ? "Too many attempts. Wait a minute and open the link again." : "This link is invalid or has expired."}</p>
      {signedIn ? (
        signedIn.emailConfirmed ? (
          <p className="text-muted">Good news: your email is already confirmed.</p>
        ) : (
          <div className="text-muted">
            Get a fresh link: <ResendVerificationButton />
          </div>
        )
      ) : (
        <p className="text-muted">
          <Link href="/login?next=/account" className="text-fg underline hover:text-accent">
            Sign in
          </Link>{" "}
          to get a fresh link from your account page.
        </p>
      )}
    </div>
  );
}
