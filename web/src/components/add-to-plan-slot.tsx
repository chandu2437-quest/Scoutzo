import { listPlans } from "@/lib/api/plans";
import { getCurrentUser } from "@/lib/api/session";
import { AddToPlan } from "./add-to-plan";

/** Server side of "Add to plan": loads the viewer's draft and upcoming plans (personal, never cached). */
export async function AddToPlanSlot({
  item,
  occasion,
  returnTo,
}: {
  item: { type: "experience" | "title"; id: string };
  occasion?: string | null;
  returnTo: string;
}) {
  const user = await getCurrentUser();
  const plans = user ? (await listPlans("all")).filter((p) => p.status === "draft" || p.status === "scheduled") : null;
  return <AddToPlan item={item} occasion={occasion} returnTo={returnTo} plans={plans} />;
}
