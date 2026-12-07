"use client";

import Link from "next/link";
import { useParams, useRouter } from "next/navigation";
import { useState } from "react";
import useSWR, { useSWRConfig } from "swr";
import {
  ApiError,
  deleteApp,
  fetchJson,
  isInProgress,
  redeployApp,
  type App,
  type DeploymentSummary,
} from "@/lib/api";
import { appUrl, duration, timeAgo } from "@/lib/format";
import { DeploymentLog } from "./DeploymentLog";
import { RuntimeLogs } from "./RuntimeLogs";
import { StatusBadge } from "./StatusBadge";

export function AppDetail() {
  const { name } = useParams<{ name: string }>();
  const appPath = `/apps/${encodeURIComponent(name)}`;

  const { data: app, error, mutate: refreshApp } = useSWR(appPath, fetchJson<App>, {
    refreshInterval: 3000,
  });
  const { data: deployments, mutate: refreshDeployments } = useSWR(
    `${appPath}/deployments`,
    fetchJson<DeploymentSummary[]>,
    { refreshInterval: 3000 },
  );

  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [redeploying, setRedeploying] = useState(false);
  const [actionError, setActionError] = useState<string | null>(null);
  const router = useRouter();
  const { mutate } = useSWRConfig();
  const [deleting, setDeleting] = useState(false);

  if (error) {
    const message =
      error instanceof ApiError && error.status === 404
        ? `No app named "${name}".`
        : `Could not load the app: ${error.message}`;
    return (
      <div className="space-y-4">
        <Link href="/" className="text-sm text-blue-600 hover:underline dark:text-blue-400">
          ← All apps
        </Link>
        <p className="text-sm text-red-600">{message}</p>
      </div>
    );
  }
  if (!app) {
    return <p className="text-sm text-zinc-500">Loading app…</p>;
  }

  // The newest deployment is shown until another one is selected
  const shown = deployments?.find((d) => d.id === selectedId) ?? deployments?.[0];
  const busy = deployments?.some((d) => isInProgress(d.status)) ?? false;

  async function handleRedeploy() {
    setRedeploying(true);
    setActionError(null);
    try {
      await redeployApp(name);
      setSelectedId(null);
      await Promise.all([refreshApp(), refreshDeployments()]);
    } catch (err) {
      setActionError(err instanceof Error ? err.message : "Redeploy failed.");
    } finally {
      setRedeploying(false);
    }
  }

  async function handleDelete() {
    const confirmed = window.confirm(
      `Delete "${name}"? It will be removed from Kubernetes along with its deployment history.`,
    );
    if (!confirmed) return;

    setDeleting(true);
    setActionError(null);
    try {
      await deleteApp(name);
      await mutate("/apps");
      router.push("/");
    } catch (err) {
      setActionError(err instanceof Error ? err.message : "Delete failed.");
      setDeleting(false);
    }
  }

  return (
    <div className="space-y-8">
      <Link href="/" className="text-sm text-blue-600 hover:underline dark:text-blue-400">
        ← All apps
      </Link>

      <section className="space-y-3">
        <div className="flex flex-wrap items-center justify-between gap-3">
          <div className="flex items-center gap-3">
            <h1 className="text-2xl font-semibold">{app.name}</h1>
            <StatusBadge status={app.status} />
          </div>
          <div className="flex gap-2">
            <button
              onClick={handleRedeploy}
              disabled={busy || redeploying || deleting}
              className="rounded-md bg-blue-600 px-4 py-2 text-sm font-medium text-white hover:bg-blue-700 disabled:opacity-50"
            >
              {busy ? "Deploying…" : "Redeploy"}
            </button>
            <button
              onClick={handleDelete}
              disabled={busy || deleting}
              className="rounded-md border border-red-300 px-4 py-2 text-sm font-medium text-red-700 hover:bg-red-50 disabled:opacity-50 dark:border-red-800 dark:text-red-400 dark:hover:bg-red-950/40"
            >
              {deleting ? "Deleting…" : "Delete"}
            </button>
          </div>
        </div>
        {actionError && <p className="text-sm text-red-600">{actionError}</p>}
        <dl className="grid gap-x-6 gap-y-1 text-sm sm:grid-cols-[auto_1fr]">
          <dt className="text-zinc-500">Source</dt>
          <dd className="truncate">{app.gitUrl ?? app.image}</dd>
          <dt className="text-zinc-500">Image</dt>
          <dd className="truncate font-mono text-xs leading-5">{app.image || "—"}</dd>
          <dt className="text-zinc-500">URL</dt>
          <dd>
            {app.status === "Running" ? (
              <a
                href={appUrl(app.name)}
                target="_blank"
                rel="noreferrer"
                className="text-blue-600 hover:underline dark:text-blue-400"
              >
                {appUrl(app.name)} ↗
              </a>
            ) : (
              "—"
            )}
          </dd>
        </dl>
      </section>

      <section className="grid gap-6 lg:grid-cols-[2fr_3fr]">
        <div>
          <h2 className="mb-3 text-lg font-semibold">Deployments</h2>
          {!deployments ? (
            <p className="text-sm text-zinc-500">Loading…</p>
          ) : deployments.length === 0 ? (
            <p className="text-sm text-zinc-500">No deployments yet.</p>
          ) : (
            <ul className="divide-y divide-zinc-200 rounded-lg border border-zinc-200 dark:divide-zinc-800 dark:border-zinc-800">
              {deployments.map((d) => (
                <li key={d.id}>
                  <button
                    onClick={() => setSelectedId(d.id)}
                    className={`w-full px-3 py-2 text-left ${
                      d.id === shown?.id
                        ? "bg-zinc-100 dark:bg-zinc-900"
                        : "hover:bg-zinc-50 dark:hover:bg-zinc-900/50"
                    }`}
                  >
                    <div className="flex items-center justify-between gap-2">
                      <span className="font-mono text-xs">{d.commitSha ?? d.image ?? "—"}</span>
                      <StatusBadge status={d.status} />
                    </div>
                    <p className="mt-1 text-xs text-zinc-500">
                      {timeAgo(d.createdAt)} · {duration(d.createdAt, d.finishedAt)}
                    </p>
                  </button>
                </li>
              ))}
            </ul>
          )}
        </div>
        <div>
          <h2 className="mb-3 text-lg font-semibold">Build log</h2>
          {shown ? (
            <DeploymentLog appName={app.name} deployment={shown} />
          ) : (
            <p className="text-sm text-zinc-500">Select a deployment to see its log.</p>
          )}
        </div>
      </section>

      <section>
        <h2 className="mb-3 text-lg font-semibold">Runtime logs</h2>
        <RuntimeLogs appName={app.name} running={app.status === "Running"} />
      </section>
    </div>
  );
}