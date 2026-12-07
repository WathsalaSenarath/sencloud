"use client";

import { useState } from "react";
import { useSWRConfig } from "swr";
import { createApp } from "@/lib/api";

const inputClass =
  "w-full rounded-md border border-zinc-300 bg-transparent px-3 py-2 text-sm outline-none focus:border-blue-500 dark:border-zinc-700";

export function DeployForm() {
  const { mutate } = useSWRConfig();
  const [name, setName] = useState("");
  const [gitUrl, setGitUrl] = useState("");
  const [error, setError] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);

  async function handleSubmit(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setSubmitting(true);
    setError(null);
    try {
      await createApp({ name: name.trim(), gitUrl: gitUrl.trim() });
      setName("");
      setGitUrl("");
      // Refresh the list now rather than waiting for the next poll
      await mutate("/apps");
    } catch (err) {
      setError(err instanceof Error ? err.message : "Deployment failed.");
    } finally {
      setSubmitting(false);
    }
  }

  return (
    <form
      onSubmit={handleSubmit}
      className="space-y-3 rounded-lg border border-zinc-200 p-4 dark:border-zinc-800"
    >
      <div className="grid gap-3 sm:grid-cols-[1fr_2fr]">
        <label className="space-y-1 text-sm">
          <span className="font-medium">App name</span>
          <input
            className={inputClass}
            value={name}
            onChange={(e) => setName(e.target.value)}
            placeholder="my-app"
            required
            maxLength={63}
            pattern="[a-z0-9]([-a-z0-9]*[a-z0-9])?"
            title="Lowercase letters, digits and '-', starting and ending with a letter or digit"
          />
        </label>
        <label className="space-y-1 text-sm">
          <span className="font-medium">Git repository (https)</span>
          <input
            className={inputClass}
            type="url"
            value={gitUrl}
            onChange={(e) => setGitUrl(e.target.value)}
            placeholder="https://github.com/user/repo"
            required
          />
        </label>
      </div>
      {error && <p className="text-sm text-red-600">{error}</p>}
      <button
        type="submit"
        disabled={submitting}
        className="rounded-md bg-blue-600 px-4 py-2 text-sm font-medium text-white hover:bg-blue-700 disabled:opacity-50"
      >
        {submitting ? "Deploying…" : "Deploy"}
      </button>
    </form>
  );
}