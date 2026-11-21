import type { Metadata } from "next";
import { PlaceholderPage } from "@/components/placeholder-page";

export const metadata: Metadata = { title: "Settings" };

export default function SettingsPage() {
  return (
    <PlaceholderPage
      title="Settings"
      description="How Scoutzo works for you."
      items={["Email and push notifications", "Alert types: available now, leaving soon, released", "How many days ahead to warn about titles leaving", "Light or dark theme"]}
    />
  );
}
