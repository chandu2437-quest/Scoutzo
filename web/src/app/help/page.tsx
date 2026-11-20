import type { Metadata } from "next";
import { PlaceholderPage } from "@/components/placeholder-page";

export const metadata: Metadata = { title: "Help" };

export default function HelpPage() {
  return (
    <PlaceholderPage
      title="Help"
      description="Answers and support."
      items={["How availability and leaving dates are worked out", "Why a title shows different services in the US and India", "Contact and feedback", "Data sources and credits"]}
    />
  );
}
