# SenCloud Dashboard

Next.js 16 + TypeScript + Tailwind CSS 4 web UI for SenCloud. It talks to the SenCloud Engine through the `/api` rewrite in `next.config.ts`.

```bash
npm ci
npm run dev      # http://localhost:3000, expects the API on http://localhost:5196
```

Set `SENCLOUD_API_URL` to point the dashboard at a different API address.

See the [main README](../README.md) for the full setup.