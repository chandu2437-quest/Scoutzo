import { redirect } from "next/navigation";
import { getCurrentUser } from "@/lib/api/session";
import { AuthForm } from "./auth-form";
import { RegisterForm } from "./register-form";
import { LogoMark } from "./logo";

/** Reads ?next= (same-site paths only) and skips the form for visitors who are already signed in. */
export async function AuthFormLoader({ searchParams, mode }: { searchParams: Promise<Record<string, string | string[] | undefined>>; mode: "signin" | "register" }) {
  const params = await searchParams;
  const next = typeof params.next === "string" && params.next.startsWith("/") && !params.next.startsWith("//") ? params.next : "/";
  if (await getCurrentUser()) redirect(next);
  if (mode === "register") return <RegisterForm next={next} />;
  const notice =
    params.reset === "1"
      ? "Your password was changed. Sign in with the new one."
      : params.plan === "1"
        ? "Sign in or create a free account to save your plan. We'll bring you right back to it."
        : undefined;
  return <AuthForm next={next} notice={notice} />;
}

export function AuthShell({ title, subtitle, wide, children }: { title: string; subtitle: string; wide?: boolean; children: React.ReactNode }) {
  return (
    <div className={`mx-auto ${wide ? "max-w-xl" : "max-w-sm"} space-y-6 py-6`}>
      <div className="space-y-2 text-center">
        <LogoMark className="mx-auto size-10 text-accent" />
        <h1 className="text-2xl font-semibold tracking-tight">{title}</h1>
        <p className="text-sm text-muted">{subtitle}</p>
      </div>
      <div className="rounded-2xl border border-border bg-surface p-6">{children}</div>
    </div>
  );
}
