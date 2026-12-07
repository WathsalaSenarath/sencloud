"use client";

import useSWR from "swr";
import { fetchText, isInProgress, type DeploymentSummary } from "@/lib/api";

interface Props {
  appName: string;
  deployment: DeploymentSummary;
}

export function DeploymentLog({ appName, deployment }: Props) {
  const path = `/apps/${encodeURIComponent(appName)}/deployments/${deployment.id}/log`;
  const running = isInProgress(deployment.status);

  // Status is part of the key so the final lines are fetched once the deployment finishes
  const { data: log, error } = useSWR([path, deployment.status], ([p]) => fetchText(p), {
    refreshInterval: running ? 2000 : 0,
  });

  return (
    <div className="space-y-2">
      {deployment.error && (
        <p className="rounded-md bg-red-50 p-3 text-sm text-red-800 dark:bg-red-950/40 dark:text-red-300">
          {deployment.error}
        </p>
      )}
      <pre className="max-h-[32rem] overflow-auto whitespace-pre-wrap rounded-lg bg-zinc-950 p-4 font-mono text-xs leading-5 text-zinc-100">
        {error ? `Could not load log: ${error.message}` : (log ?? "Loading log…")}
      </pre>
    </div>
  );
}