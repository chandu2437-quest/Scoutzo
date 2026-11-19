import Link from "next/link";

export default function NotFound() {
  return (
    <div className="mx-auto max-w-lg py-16 text-center">
      <h1 className="text-2xl font-semibold">Not found</h1>
      <p className="mt-2 text-muted">We couldn&apos;t find that page or title.</p>
      <Link href="/browse" className="mt-6 inline-block text-sm font-medium text-accent hover:underline">
        Browse the catalog
      </Link>
    </div>
  );
}
