import type { ReactNode } from "react";
import LanguageSwitcher from "../../components/LanguageSwitcher";

export default function AuthCard({ title, children }: { title: string; children: ReactNode }) {
  return (
    <main className="mx-auto mt-[10vh] grid max-w-sm gap-4 rounded-lg border border-zinc-200 bg-white p-8">
      <div className="flex justify-end">
        <LanguageSwitcher />
      </div>
      <h1 className="text-3xl font-bold">{title}</h1>
      {children}
    </main>
  );
}

export { inputClass, linkClass, primaryButtonClass } from "../../components/styles";
