# CloudVault Client

Standalone React + TypeScript frontend for the **CloudVault** file management platform.

## Tech Stack
- **React 19** + **TypeScript (strict)**
- **Vite 6** (code splitting & vendor chunking)
- **Tailwind CSS v4** + **Radix UI / shadcn/ui** primitives
- **TanStack Query** + **Axios** (automatic 401 refresh-token rotation queue)
- **React Router** + **React Hook Form** + **Zod**
- **Lucide Icons** + **Sonner**

## Local Development

```bash
npm install
npm run dev
```

By default, the dev server runs at `http://localhost:5173` and proxies `/api` requests to `http://localhost:5024`.

To target a different API origin, copy `.env.example` to `.env.local` and set `VITE_API_BASE_URL`.

## Scripts

```bash
npm run typecheck   # Type-check with TypeScript
npm run build       # Production build to dist/
npm run preview     # Preview production bundle locally
```
