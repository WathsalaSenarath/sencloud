"use client";

import Link from "next/link";
import useSWR from "swr";
import { fetchJson, type App } from "@/lib/api";
import { appUrl, timeAgo } from "@/lib/format";
import { StatusBadge } from "./StatusBadge";

export function AppList() {
  // Polling keeps statuses current while builds run in the background
  const { data: apps, error, isLoading } = useSWR("/apps", fetchJson<App[]>, {
    refreshInterval: 3000,
  });

  if (error) {
    return <p className="text-sm text-red-600">Could not load apps: {error.message}</p>;
  }
  if (isLoading || !apps) {
    return <p className="text-sm text-zinc-500">Loading apps…</p>;
  }
  if (apps.length === 0) {
    return <p className="text-sm text-zinc-500">No apps yet. Deploy one above.</p>;
  }

  return (
    <ul className="divide-y divide-zinc-200 rounded-lg border border-zinc-200 dark:divide-zinc-800 dark:border-zinc-800">
      {apps.map((app) => (
        <li key={app.id} className="flex items-center justify-between gap-4 px-4 py-3">
          <div className="min-w-0">
            <Link href={`/apps/${app.name}`} className="font-medium hover:underline">
              {app.name}
            </Link>
            <p className="truncate text-xs text-zinc-500">
              {app.gitUrl ?? app.image} · created {timeAgo(app.createdAt)}
            </p>
          </div>
          <div className="flex shrink-0 items-center gap-3">
            {app.status === "Running" && (
              <a
                href={appUrl(app.name)}
                target="_blank"
                rel="noreferrer"
                className="text-xs text-blue-600 hover:underline dark:text-blue-400"
              >
                Open ↗
              </a>
            )}
            <StatusBadge status={app.status} />
          </div>
        </li>
      ))}
    </ul>
  );
}