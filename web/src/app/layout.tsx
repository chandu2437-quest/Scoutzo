import { UsageTracker } from "@/components/usage-tracker";
import type { Metadata } from "next";
import { Geist, Geist_Mono } from "next/font/google";
import Link from "next/link";
import { Suspense } from "react";
import { HeaderSearch } from "@/components/header-search";
import { HeaderSearchSlot } from "@/components/header-search-slot";
import { LocationSlot, LocationSlotFallback } from "@/components/location-slot";
import { LogoMark } from "@/components/logo";
import { UserMenuFallback, UserMenuSlot } from "@/components/user-menu-slot";
import { VerifyEmailBanner } from "@/components/verify-email-banner";
import { unsplashHome } from "@/lib/photos";
import "./globals.css";

const geistSans = Geist({ variable: "--font-geist-sans", subsets: ["latin"] });
const geistMono = Geist_Mono({ variable: "--font-geist-mono", subsets: ["latin"] });

export const metadata: Metadata = {
  title: { default: "Scoutzo", template: "%s · Scoutzo" },
  description: "Make your free time count: ideas for tonight, weekends, movie nights, dates and trips, and what to watch in your country.",
};

const themeScript = `try{var t=localStorage.getItem("scoutzo-theme");if(t==="light"||t==="dark"||t==="system")document.documentElement.dataset.theme=t}catch(e){}`;

export default function RootLayout({ children }: LayoutProps<"/">) {
  return (
    // suppressHydrationWarning: the theme script sets data-theme on <html> before React hydrates.
    <html lang="en" suppressHydrationWarning className={`${geistSans.variable} ${geistMono.variable} h-full antialiased`}>
      <head>
        {/* The viewer's Theme choice (light / dark; none = system), applied before first paint so there's no flash. */}
        <script dangerouslySetInnerHTML={{ __html: themeScript }} />
      </head>
      <body className="flex min-h-full flex-col font-sans">
        <UsageTracker />
        <header className="sticky top-0 z-20 border-b border-border bg-bg/85 backdrop-blur">
          {/* One row: logo, Movies / Restaurants / Activities / My plans, location + search, menu. The movie filters live on /movies. */}
          <div className="mx-auto flex h-14 max-w-screen-2xl items-center gap-x-2 px-4 sm:gap-x-3 sm:px-6 md:gap-x-4">
            <Link href="/" className="flex h-14 shrink-0 items-center gap-2 font-semibold tracking-tight" aria-label="Scoutzo home">
              <LogoMark className="size-7 text-accent" />
              <span className="text-gradient hidden text-lg font-bold sm:inline">Scoutzo</span>
            </Link>
            <nav aria-label="Sections" className="flex shrink-0 items-center">
              <Link href="/movies" className="rounded-full px-2.5 py-1.5 text-sm text-muted transition hover:bg-surface hover:text-fg sm:px-3">
                Movies
              </Link>
              {/* On phones these two live in the ☰ menu, to keep the header on one row. */}
              <Link href="/restaurants" className="hidden rounded-full px-3 py-1.5 text-sm text-muted transition hover:bg-surface hover:text-fg sm:inline-block">
                Restaurants
              </Link>
              <Link href="/activities" className="hidden rounded-full px-3 py-1.5 text-sm text-muted transition hover:bg-surface hover:text-fg sm:inline-block">
                Activities
              </Link>
              {/* Trip discovery where the flag is on; otherwise this address shows getaway ideas. Also in the ☰ menu. */}
              <Link href="/discover/vacation" className="hidden rounded-full px-3 py-1.5 text-sm text-muted transition hover:bg-surface hover:text-fg md:inline-block">
                Trips
              </Link>
              {/* Shown where there's room; always in the ☰ menu. */}
              <Link href="/plans" className="hidden rounded-full px-3 py-1.5 text-sm text-muted transition hover:bg-surface hover:text-fg lg:inline-block">
                My plans
              </Link>
            </nav>
            <div className="flex min-w-0 flex-1 items-center gap-2 md:ml-auto md:flex-none">
              <Suspense fallback={<LocationSlotFallback />}>
                <LocationSlot />
              </Suspense>
              {/* Trips join the search once the flag is on; until the flag is read, the search works without them. */}
              <Suspense fallback={<HeaderSearch />}>
                <HeaderSearchSlot />
              </Suspense>
            </div>
            <Suspense fallback={<UserMenuFallback />}>
              <UserMenuSlot />
            </Suspense>
          </div>
        </header>
        <Suspense fallback={null}>
          <VerifyEmailBanner />
        </Suspense>
        <main className="mx-auto w-full max-w-screen-2xl flex-1 px-4 py-5 sm:px-6 sm:py-6">{children}</main>
        <footer className="space-y-1 border-t border-border px-4 py-6 text-center text-xs text-muted">
          <p>Scoutzo · preview</p>
          <p>
            Title data and images from{" "}
            <a href="https://www.themoviedb.org/" target="_blank" rel="noopener noreferrer" className="underline hover:text-fg">
              TMDB
            </a>
            . This product uses the TMDB API but is not endorsed or certified by TMDB.
          </p>
          <p>
            Idea photos from{" "}
            <a href={unsplashHome} target="_blank" rel="noopener noreferrer" className="underline hover:text-fg">
              Unsplash
            </a>
            ; each photographer is credited on the idea&apos;s page.
          </p>
        </footer>
      </body>
    </html>
  );
}
