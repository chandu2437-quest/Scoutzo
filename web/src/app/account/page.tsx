import type { Metadata } from "next";
import Link from "next/link";
import { redirect } from "next/navigation";
import { Suspense } from "react";
import { signOut } from "@/app/actions/auth";
import { ProfileForm } from "@/components/profile-form";
import { getCurrentUser } from "@/lib/api/session";
import { formatDate } from "@/lib/format";

export const metadata: Metadata = { title: "Account" };

export default function AccountPage() {
  return (
    <div className="mx-auto max-w-xl space-y-6">
      <h1 className="text-2xl font-semibold tracking-tight">Account</h1>
      <Suspense fallback={<div className="h-64 animate-pulse rounded-xl bg-surface" />}>
        <Profile />
      </Suspense>
    </div>
  );
}

async function Profile() {
  const user = await getCurrentUser();
  if (!user) redirect("/login?next=/account");

  return (
    <>
      <section className="space-y-5 rounded-xl border border-border bg-surface p-5">
        <ProfileForm displayName={user.displayName} />
        <dl className="grid grid-cols-[8rem_1fr] gap-y-2 text-sm">
          <dt className="text-muted">Email</dt>
          <dd>{user.email}</dd>
          <dt className="text-muted">Member since</dt>
          <dd>{formatDate(user.createdAt.slice(0, 10))}</dd>
        </dl>
      </section>
      <div className="flex flex-wrap items-center gap-3">
        <Link href="/saved" className="rounded-lg border border-border px-4 py-2 text-sm hover:border-accent">
          Your saved titles
        </Link>
        <form action={signOut}>
          <button type="submit" className="rounded-lg px-4 py-2 text-sm text-muted hover:text-danger">
            Sign out
          </button>
        </form>
      </div>
      <p className="text-xs text-muted">Changing your email or password, and deleting your account, are coming soon.</p>
    </>
  );
}
