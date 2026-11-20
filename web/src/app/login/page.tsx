import type { Metadata } from "next";
import { Suspense } from "react";
import { AuthFormLoader, AuthShell } from "@/components/auth-page";

export const metadata: Metadata = { title: "Sign in" };

export default function LoginPage(props: PageProps<"/login">) {
  return (
    <AuthShell title="Welcome back" subtitle="Sign in to see your saved titles and collections.">
      <Suspense fallback={<div className="h-72 animate-pulse rounded-xl bg-surface" />}>
        <AuthFormLoader searchParams={props.searchParams} mode="signin" />
      </Suspense>
    </AuthShell>
  );
}
