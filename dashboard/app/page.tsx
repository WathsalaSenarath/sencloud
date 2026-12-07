import { AppList } from "@/components/AppList";
import { DeployForm } from "@/components/DeployForm";

export default function Home() {
  return (
    <main className="mx-auto w-full max-w-4xl space-y-8 px-6 py-10">
      <section>
        <h2 className="mb-3 text-lg font-semibold">Deploy from Git</h2>
        <DeployForm />
      </section>
      <section>
        <h2 className="mb-3 text-lg font-semibold">Apps</h2>
        <AppList />
      </section>
    </main>
  );
}