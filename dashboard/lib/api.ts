export type AppStatus = "Pending" | "Building" | "Deploying" | "Running" | "Failed";
export type DeploymentStatus = "Queued" | "Building" | "Deploying" | "Succeeded" | "Failed";

export interface App {
  id: string;
  name: string;
  image: string;
  gitUrl: string | null;
  port: number;
  status: AppStatus;
  createdAt: string;
}

export interface DeploymentSummary {
  id: string;
  status: DeploymentStatus;
  image: string | null;
  commitSha: string | null;
  error: string | null;
  createdAt: string;
  finishedAt: string | null;
}

export interface CreateAppInput {
  name: string;
  gitUrl?: string;
  image?: string;
  port?: number;
}

// Requests go through the rewrite in next.config.ts
const API = "/api";

export class ApiError extends Error {
  readonly status: number;

  constructor(message: string, status: number) {
    super(message);
    this.status = status;
  }
}

// The Engine returns ProblemDetails for validation errors and { error } for conflicts
async function readError(res: Response): Promise<string> {
  try {
    const body = await res.json();
    if (body.errors) {
      return Object.values(body.errors as Record<string, string[]>).flat().join(" ");
    }
    return body.error ?? body.detail ?? body.title ?? res.statusText;
  } catch {
    return res.statusText;
  }
}

async function send(path: string, init?: RequestInit): Promise<Response> {
  const res = await fetch(`${API}${path}`, init);
  if (!res.ok) {
    throw new ApiError(await readError(res), res.status);
  }
  return res;
}

export async function fetchJson<T>(path: string): Promise<T> {
  const res = await send(path);
  return (await res.json()) as T;
}

export async function fetchText(path: string): Promise<string> {
  const res = await send(path);
  return res.text();
}

export async function createApp(input: CreateAppInput): Promise<void> {
  await send("/apps", {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(input),
  });
}

export async function redeployApp(name: string): Promise<void> {
  await send(`/apps/${encodeURIComponent(name)}/deploy`, { method: "POST" });
}

export function isInProgress(status: AppStatus | DeploymentStatus): boolean {
  return status === "Queued" || status === "Building" || status === "Deploying";
}

export async function deleteApp(name: string): Promise<void> {
  await send(`/apps/${encodeURIComponent(name)}`, { method: "DELETE" });
}