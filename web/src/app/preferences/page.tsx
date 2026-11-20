import type { Metadata } from "next";
import { PlaceholderPage } from "@/components/placeholder-page";

export const metadata: Metadata = { title: "Preferences" };

export default function PreferencesPage() {
  return (
    <PlaceholderPage
      title="Preferences"
      description="What you like to watch, so recommendations fit you."
      items={["Languages you watch (Telugu, Hindi, Tamil, Malayalam, Korean, English)", "Favourite and disliked genres", "The streaming services you subscribe to"]}
    />
  );
}
