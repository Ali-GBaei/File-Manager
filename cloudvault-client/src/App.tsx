import { lazy, Suspense } from "react";
import { BrowserRouter, Navigate, Route, Routes } from "react-router-dom";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { Loader2 } from "lucide-react";
import { Toaster } from "sonner";
import { ErrorBoundary } from "@/components/common/ErrorBoundary";
import { AppShell } from "@/components/layout/AppShell";
import { AuthProvider } from "@/features/auth/AuthContext";
import { ThemeProvider, useTheme } from "@/features/theme/ThemeProvider";
import { ProtectedRoute } from "@/pages/auth/ProtectedRoute";

const LoginPage = lazy(() => import("@/pages/auth/LoginPage").then((m) => ({ default: m.LoginPage })));
const RegisterPage = lazy(() => import("@/pages/auth/RegisterPage").then((m) => ({ default: m.RegisterPage })));
const PublicSharePage = lazy(() => import("@/pages/PublicSharePage").then((m) => ({ default: m.PublicSharePage })));
const DashboardPage = lazy(() => import("@/pages/DashboardPage").then((m) => ({ default: m.DashboardPage })));
const FileExplorerPage = lazy(() => import("@/pages/FileExplorerPage").then((m) => ({ default: m.FileExplorerPage })));
const RecentPage = lazy(() => import("@/pages/RecentPage").then((m) => ({ default: m.RecentPage })));
const StarredPage = lazy(() => import("@/pages/StarredPage").then((m) => ({ default: m.StarredPage })));
const SharedPage = lazy(() => import("@/pages/SharedPage").then((m) => ({ default: m.SharedPage })));
const TrashPage = lazy(() => import("@/pages/TrashPage").then((m) => ({ default: m.TrashPage })));
const StoragePage = lazy(() => import("@/pages/StoragePage").then((m) => ({ default: m.StoragePage })));
const SettingsPage = lazy(() => import("@/pages/SettingsPage").then((m) => ({ default: m.SettingsPage })));

const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      staleTime: 30_000,
      retry: 1,
      refetchOnWindowFocus: false,
    },
  },
});

function PageFallback() {
  return (
    <div className="flex min-h-[240px] items-center justify-center text-muted-foreground">
      <Loader2 className="h-5 w-5 animate-spin" />
    </div>
  );
}

function ThemedToaster() {
  const { theme } = useTheme();
  return <Toaster theme={theme} position="bottom-right" richColors={false} />;
}

export default function App() {
  return (
    <ErrorBoundary>
      <ThemeProvider>
        <QueryClientProvider client={queryClient}>
          <AuthProvider>
            <BrowserRouter>
              <Suspense fallback={<PageFallback />}>
                <Routes>
                  <Route path="/login" element={<LoginPage />} />
                  <Route path="/register" element={<RegisterPage />} />
                  <Route path="/s/:token" element={<PublicSharePage />} />

                  <Route
                    path="/*"
                    element={
                      <ProtectedRoute>
                        <AppShell>
                          <Suspense fallback={<PageFallback />}>
                            <Routes>
                              <Route index element={<DashboardPage />} />
                              <Route path="files" element={<FileExplorerPage />} />
                              <Route path="files/:folderId" element={<FileExplorerPage />} />
                              <Route path="recent" element={<RecentPage />} />
                              <Route path="starred" element={<StarredPage />} />
                              <Route path="shared" element={<SharedPage />} />
                              <Route path="trash" element={<TrashPage />} />
                              <Route path="storage" element={<StoragePage />} />
                              <Route path="settings" element={<SettingsPage />} />
                              <Route path="*" element={<Navigate to="/" replace />} />
                            </Routes>
                          </Suspense>
                        </AppShell>
                      </ProtectedRoute>
                    }
                  />
                </Routes>
              </Suspense>
            </BrowserRouter>
            <ThemedToaster />
          </AuthProvider>
        </QueryClientProvider>
      </ThemeProvider>
    </ErrorBoundary>
  );
}
