import type { AppStatus, DeploymentStatus } from "@/lib/api";

type Status = AppStatus | DeploymentStatus;

const colours: Record<Status, string> = {
  Running: "bg-green-100 text-green-800 dark:bg-green-900/40 dark:text-green-300",
  Succeeded: "bg-green-100 text-green-800 dark:bg-green-900/40 dark:text-green-300",
  Queued: "bg-amber-100 text-amber-800 dark:bg-amber-900/40 dark:text-amber-300",
  Building: "bg-amber-100 text-amber-800 dark:bg-amber-900/40 dark:text-amber-300",
  Deploying: "bg-amber-100 text-amber-800 dark:bg-amber-900/40 dark:text-amber-300",
  Failed: "bg-red-100 text-red-800 dark:bg-red-900/40 dark:text-red-300",
  Pending: "bg-zinc-100 text-zinc-700 dark:bg-zinc-800 dark:text-zinc-300",
};

const inProgress = new Set<Status>(["Queued", "Building", "Deploying"]);

export function StatusBadge({ status }: { status: Status }) {
  return (
    <span
      className={`inline-flex items-center gap-1.5 rounded-full px-2.5 py-0.5 text-xs font-medium ${colours[status]}`}
    >
      <span
        className={`h-1.5 w-1.5 rounded-full bg-current ${inProgress.has(status) ? "animate-pulse" : ""}`}
      />
      {status}
    </span>
  );
}