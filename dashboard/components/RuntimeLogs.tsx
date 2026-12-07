"use client";

import useSWR from "swr";
import { fetchText } from "@/lib/api";

interface Props {
  appName: string;
  running: boolean;
}

export function RuntimeLogs({ appName, running }: Props) {
  // A null key tells SWR not to fetch while the app has no running pod
  const { data: logs, error } = useSWR(
    running ? `/apps/${encodeURIComponent(appName)}/logs?tail=200` : null,
    fetchText,
    { refreshInterval: 3000 },
  );

  if (!running) {
    return <p className="text-sm text-zinc-500">Logs are available while the app is running.</p>;
  }

  return (
    <pre className="max-h-[24rem] overflow-auto whitespace-pre-wrap rounded-lg bg-zinc-950 p-4 font-mono text-xs leading-5 text-zinc-100">
      {error
        ? `Could not load logs: ${error.message}`
        : logs === undefined
          ? "Loading logs…"
          : logs || "No output yet. Open the app to generate some requests."}
    </pre>
  );
}