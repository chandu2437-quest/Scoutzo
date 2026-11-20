import type { Metadata } from "next";
import { Geist, Geist_Mono } from "next/font/google";
import Link from "next/link";
import "./globals.css";

const geistSans = Geist({ variable: "--font-geist-sans", subsets: ["latin"] });
const geistMono = Geist_Mono({ variable: "--font-geist-mono", subsets: ["latin"] });

export const metadata: Metadata = {
  title: { default: "BingeRadar", template: "%s · BingeRadar" },
  description: "Find what to watch and where it's streaming in your country.",
};

export default function RootLayout({ children }: LayoutProps<"/">) {
  return (
    <html lang="en" className={`${geistSans.variable} ${geistMono.variable} h-full antialiased`}>
      <body className="flex min-h-full flex-col font-sans">
        <header className="sticky top-0 z-10 border-b border-border bg-bg/85 backdrop-blur">
          <nav className="mx-auto flex h-14 max-w-7xl items-center gap-6 px-4 sm:px-6">
            <Link href="/" className="flex items-center gap-2 font-semibold tracking-tight">
              <span aria-hidden className="grid size-7 place-items-center rounded-full bg-accent text-sm text-accent-fg">◉</span>
              BingeRadar
            </Link>
            <Link href="/browse" className="text-sm text-muted hover:text-fg">
              Browse
            </Link>
            <Link href="/new-and-leaving" className="text-sm text-muted hover:text-fg">
              New &amp; leaving
            </Link>
          </nav>
        </header>
        <main className="mx-auto w-full max-w-7xl flex-1 px-4 py-6 sm:px-6 sm:py-8">{children}</main>
        <footer className="space-y-1 border-t border-border px-4 py-6 text-center text-xs text-muted">
          <p>BingeRadar · preview</p>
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
