import { getCurrentUser } from "@/lib/api/session";
import { MenuIcon } from "./icons";
import { UserMenu } from "./user-menu";

/** Server wrapper: tells the menu who is signed in. */
export async function UserMenuSlot() {
  const user = await getCurrentUser();
  return <UserMenu user={user ? { displayName: user.displayName } : null} />;
}

export function UserMenuFallback() {
  return (
    <span className="ml-auto grid size-9 shrink-0 place-items-center rounded-full border border-border text-muted/60 md:ml-0">
      <MenuIcon />
    </span>
  );
}
