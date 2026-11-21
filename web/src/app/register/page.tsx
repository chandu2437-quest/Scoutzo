import type { Metadata } from "next";
import { Suspense } from "react";
import { AuthFormLoader, AuthShell } from "@/components/auth-page";

export const metadata: Metadata = { title: "Create account" };

export default function RegisterPage(props: PageProps<"/register">) {
  return (
    <AuthShell wide title="Create your account" subtitle="Save titles, build collections and plan what to do next.">
      <Suspense fallback={<div className="h-96 animate-pulse rounded-xl bg-surface" />}>
        <AuthFormLoader searchParams={props.searchParams} mode="register" />
      </Suspense>
    </AuthShell>
  );
}
