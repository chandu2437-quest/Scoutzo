import type { Metadata } from "next";
import { AuthShell } from "@/components/auth-page";
import { ForgotPasswordForm } from "@/components/email-forms";

export const metadata: Metadata = { title: "Forgot password" };

export default function ForgotPasswordPage() {
  return (
    <AuthShell title="Forgot your password?" subtitle="Enter your email and we'll send you a link to choose a new one.">
      <ForgotPasswordForm />
    </AuthShell>
  );
}
