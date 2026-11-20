import type { Metadata } from "next";
import { Geist, Geist_Mono } from "next/font/google";
import Link from "next/link";
import { Suspense } from "react";
import { CategoryMenus, CategoryMenusFallback } from "@/components/category-menus";
import { HeaderSearch } from "@/components/header-search";
import { LocationSlot, LocationSlotFallback } from "@/components/location-slot";
import { LogoMark } from "@/components/logo";
import { UserMenuFallback, UserMenuSlot } from "@/components/user-menu-slot";
import "./globals.css";

const geistSans = Geist({ variable: "--font-geist-sans", subsets: ["latin"] });
const geistMono = Geist_Mono({ variable: "--font-geist-mono", subsets: ["latin"] });

export const metadata: Metadata = {
  title: { default: "Quest", template: "%s · Quest" },
  description: "Find what to watch and where it's streaming in your country.",
};

export default function RootLayout({ children }: LayoutProps<"/">) {
  return (
    <html lang="en" className={`${geistSans.variable} ${geistMono.variable} h-full antialiased`}>
      <body className="flex min-h-full flex-col font-sans">
        <header className="sticky top-0 z-20 border-b border-border bg-bg/85 backdrop-blur">
          {/* One row on desktop: logo, categories, search, menu. On phones the categories wrap to a second row. */}
          <div className="mx-auto flex max-w-7xl flex-wrap items-center gap-x-3 px-4 sm:px-6 md:h-14 md:flex-nowrap md:gap-x-4">
            <Link href="/" className="flex h-14 shrink-0 items-center gap-2 font-semibold tracking-tight" aria-label="Quest home">
              <LogoMark className="size-7 text-accent" />
              <span className="hidden sm:inline">Quest</span>
            </Link>
            <nav aria-label="Categories" className="order-last -mx-2 flex w-full items-center gap-0.5 pb-2 md:order-none md:mx-0 md:w-auto md:pb-0">
              <Suspense fallback={<CategoryMenusFallback />}>
                <CategoryMenus />
              </Suspense>
            </nav>
            <div className="flex min-w-0 flex-1 items-center gap-2 md:ml-auto md:flex-none">
              <Suspense fallback={<LocationSlotFallback />}>
                <LocationSlot />
              </Suspense>
              <HeaderSearch />
            </div>
            <Suspense fallback={<UserMenuFallback />}>
              <UserMenuSlot />
            </Suspense>
          </div>
        </header>
        <main className="mx-auto w-full max-w-7xl flex-1 px-4 py-6 sm:px-6 sm:py-8">{children}</main>
        <footer className="space-y-1 border-t border-border px-4 py-6 text-center text-xs text-muted">
          <p>Quest · preview</p>
          <p>
            Title data and images from{" "}
            <a href="https://www.themoviedb.org/" target="_blank" rel="noopener noreferrer" className="underline hover:text-fg">
              TMDB
            </a>
            . This product uses the TMDB API but is not endorsed or certified by TMDB.
          </p>
        </footer>
      </body>
    </html>
  );
}
