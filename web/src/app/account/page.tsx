import type { Metadata } from "next";
import { PlaceholderPage } from "@/components/placeholder-page";

export const metadata: Metadata = { title: "Account" };

export default function AccountPage() {
  return (
    <PlaceholderPage
      title="Account"
      description="Your profile and sign-in."
      items={["Sign in and sign out", "Display name and email", "Country (US or India)", "Delete your account and data"]}
    />
  );
}
