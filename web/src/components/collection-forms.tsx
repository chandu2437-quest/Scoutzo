"use client";

import { useActionState, useState } from "react";
import { createCollectionForm, deleteCollection, renameCollection, type FormResult } from "@/app/actions/collections";

const inputClass = "h-10 min-w-0 rounded-lg border border-border bg-bg px-3 text-sm outline-none focus:border-accent";

export function NewCollectionForm() {
  const [state, action, pending] = useActionState<FormResult, FormData>(createCollectionForm, {});
  return (
    <form action={action} className="space-y-1">
      <div className="flex gap-2">
        <input name="name" required maxLength={60} placeholder="New collection name" aria-label="New collection name" className={`${inputClass} w-56`} />
        <button type="submit" disabled={pending} className="h-10 rounded-lg bg-accent px-4 text-sm font-semibold text-accent-fg hover:opacity-90 disabled:opacity-60">
          Create
        </button>
      </div>
      {state.error && <p className="text-xs text-danger">{state.error}</p>}
    </form>
  );
}

/** Rename and delete for a named collection (the Watchlist has neither). */
export function CollectionSettings({ id, name }: { id: string; name: string }) {
  const [state, action, pending] = useActionState<FormResult, FormData>(renameCollection.bind(null, id), {});
  const [confirming, setConfirming] = useState(false);

  return (
    <div className="flex flex-wrap items-start gap-2">
      <form action={action} className="space-y-1">
        <div className="flex gap-2">
          <input name="name" defaultValue={name} required maxLength={60} aria-label="Collection name" className={`${inputClass} w-48`} />
          <button type="submit" disabled={pending} className="h-10 rounded-lg border border-border px-3 text-sm hover:border-accent disabled:opacity-60">
            Rename
          </button>
        </div>
        {state.error && <p className="text-xs text-danger">{state.error}</p>}
      </form>
      {confirming ? (
        <form action={deleteCollection.bind(null, id)} className="flex gap-2">
          <button type="submit" className="h-10 rounded-lg bg-danger px-3 text-sm font-semibold text-white hover:opacity-90">
            Delete collection
          </button>
          <button type="button" onClick={() => setConfirming(false)} className="h-10 px-2 text-sm text-muted hover:text-fg">
            Cancel
          </button>
        </form>
      ) : (
        <button type="button" onClick={() => setConfirming(true)} className="h-10 rounded-lg px-3 text-sm text-muted hover:text-danger">
          Delete…
        </button>
      )}
    </div>
  );
}
