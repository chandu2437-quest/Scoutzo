import { getCurrentUser } from "@/lib/api/session";
import { ResendVerificationButton } from "./email-forms";
import { HideOnPaths } from "./hide-on-paths";

/** A slim reminder under the header for signed-in visitors who haven't confirmed their email yet (accounts work meanwhile). */
export async function VerifyEmailBanner() {
  const user = await getCurrentUser();
  if (!user || user.emailConfirmed) return null;

  return (
    <HideOnPaths paths={["/verify-email"]}>
      <div className="border-b border-border bg-accent/10">
        <div className="mx-auto flex max-w-screen-2xl flex-wrap items-center gap-x-3 gap-y-1 px-4 py-2 text-sm sm:px-6">
          <p>
            Please confirm your email: we sent a link to{" "}
            <strong className="break-all">{user.email}</strong>.
          </p>
          <ResendVerificationButton />
        </div>
      </div>
    </HideOnPaths>
  );
}
