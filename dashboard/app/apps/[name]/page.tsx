import { Suspense } from "react";
import { AppDetail } from "@/components/AppDetail";

export default function AppPage() {
  return (
    <main className="mx-auto w-full max-w-4xl px-6 py-10">
      {/* The app name comes from the URL, so it is only known at request time */}
      <Suspense fallback={<p className="text-sm text-zinc-500">Loading app…</p>}>
        <AppDetail />
      </Suspense>
    </main>
  );
}