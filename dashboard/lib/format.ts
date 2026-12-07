const relative = new Intl.RelativeTimeFormat("en", { numeric: "auto" });

const appsDomain = process.env.NEXT_PUBLIC_APPS_DOMAIN ?? "127.0.0.1.nip.io";

export function appUrl(name: string): string {
  return `http://${name}.${appsDomain}`;
}

export function timeAgo(iso: string): string {
  const seconds = Math.round((new Date(iso).getTime() - Date.now()) / 1000);
  const units: [Intl.RelativeTimeFormatUnit, number][] = [
    ["day", 86_400],
    ["hour", 3_600],
    ["minute", 60],
  ];
  for (const [unit, size] of units) {
    if (Math.abs(seconds) >= size) {
      return relative.format(Math.round(seconds / size), unit);
    }
  }
  return relative.format(seconds, "second");
}

export function duration(start: string, end: string | null): string {
  if (!end) return "—";
  const seconds = Math.round((new Date(end).getTime() - new Date(start).getTime()) / 1000);
  return seconds < 60 ? `${seconds}s` : `${Math.floor(seconds / 60)}m ${seconds % 60}s`;
}