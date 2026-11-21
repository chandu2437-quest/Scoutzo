import type { Metadata } from "next";
import Link from "next/link";
import { Suspense } from "react";
import { AuthShell } from "@/components/auth-page";
import { ResetPasswordForm } from "@/components/email-forms";

export const metadata: Metadata = { title: "Choose a new password", referrer: "no-referrer" };

export default function ResetPasswordPage(props: PageProps<"/reset-password">) {
  return (
    <AuthShell title="Choose a new password" subtitle="This also signs you out on your other devices.">
      <Suspense fallback={<div className="h-64 animate-pulse rounded-xl bg-surface" />}>
        <LinkValues searchParams={props.searchParams} />
      </Suspense>
    </AuthShell>
  );
}

/** The link from the email carries ?user=…&token=…; they go back to the API with the new password. */
async function LinkValues({ searchParams }: { searchParams: Promise<Record<string, string | string[] | undefined>> }) {
  const { user, token } = await searchParams;
  if (typeof user !== "string" || typeof token !== "string" || !user || !token) {
    return (
      <div className="space-y-3 text-sm">
        <p>This link is incomplete. Open the latest reset email and use its button, or request a new link.</p>
        <Link href="/forgot-password" className="text-fg underline hover:text-accent">
          Request a new link
        </Link>
      </div>
    );
  }

  return <ResetPasswordForm userId={user} token={token} />;
}
