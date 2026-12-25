import { useState } from "react";
import { useQuery } from "@tanstack/react-query";
import { Link, useNavigate } from "react-router-dom";
import {
  ArrowRight,
  File,
  Folder,
  FolderPlus,
  HardDrive,
  Share2,
  Trash2,
  Upload,
} from "lucide-react";
import { CreateFolderDialog } from "@/components/files/CreateFolderDialog";
import { FileTypeIcon } from "@/components/files/FileTypeIcon";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { Skeleton } from "@/components/ui/skeleton";
import { useAuth } from "@/features/auth/AuthContext";
import { CATEGORY_LABELS, dashboardApi } from "@/lib/files";
import { formatBytes, formatDate } from "@/lib/utils";

const BAR_SHADES = [
  "bg-foreground",
  "bg-foreground/75",
  "bg-foreground/55",
  "bg-foreground/40",
  "bg-foreground/25",
  "bg-foreground/15",
];

export function DashboardPage() {
  const { user } = useAuth();
  const navigate = useNavigate();
  const [newFolderOpen, setNewFolderOpen] = useState(false);

  const { data, isLoading, isError } = useQuery({
    queryKey: ["dashboard", "summary"],
    queryFn: dashboardApi.getSummary,
  });

  const firstName = user?.displayName?.split(" ")[0] ?? "there";

  return (
    <div className="space-y-8">
      {/* Header */}
      <div className="flex flex-col justify-between gap-4 border-b border-border pb-6 sm:flex-row sm:items-end">
        <div>
          <h1 className="text-2xl font-semibold tracking-tight">Welcome back, {firstName}</h1>
          <p className="mt-1 text-sm text-muted-foreground">
            Overview of your storage usage, recent activity, and file distribution.
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-2">
          <Button variant="outline" size="sm" onClick={() => setNewFolderOpen(true)}>
            <FolderPlus className="h-3.5 w-3.5" />
            <span>New folder</span>
          </Button>
          <Button size="sm" onClick={() => navigate("/files?action=upload")}>
            <Upload className="h-3.5 w-3.5" />
            <span>Upload files</span>
          </Button>
        </div>
      </div>

      {isError && (
        <Card className="border-dashed">
          <CardHeader>
            <CardTitle className="text-base">Unable to load dashboard summary</CardTitle>
            <CardDescription>Ensure the CloudVault API is running and try refreshing.</CardDescription>
          </CardHeader>
        </Card>
      )}

      {/* Metrics Grid */}
      <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
        <Card>
          <CardHeader className="flex flex-row items-center justify-between space-y-0 pb-2">
            <CardTitle className="text-xs font-medium uppercase tracking-wider text-muted-foreground">
              Storage Used
            </CardTitle>
            <HardDrive className="h-4 w-4 text-muted-foreground" />
          </CardHeader>
          <CardContent className="space-y-2.5">
            {isLoading ? (
              <Skeleton className="h-7 w-28" />
            ) : (
              <>
                <div className="flex items-baseline justify-between gap-2">
                  <span className="text-2xl font-semibold tabular-nums">
                    {formatBytes(data?.usedBytes ?? 0)}
                  </span>
                  <span className="text-xs text-muted-foreground tabular-nums">
                    of {formatBytes(data?.quotaBytes ?? 0)}
                  </span>
                </div>
                <div className="h-1.5 w-full overflow-hidden rounded-full bg-secondary">
                  <div
                    className="h-full bg-foreground transition-all duration-300"
                    style={{ width: `${Math.min(100, Math.max(0, data?.usagePercentage ?? 0))}%` }}
                  />
                </div>
                <p className="text-xs text-muted-foreground tabular-nums">
                  {formatBytes(data?.availableBytes ?? 0)} available ({data?.usagePercentage ?? 0}%)
                </p>
              </>
            )}
          </CardContent>
        </Card>

        <Card>
          <CardHeader className="flex flex-row items-center justify-between space-y-0 pb-2">
            <CardTitle className="text-xs font-medium uppercase tracking-wider text-muted-foreground">
              Total Files
            </CardTitle>
            <File className="h-4 w-4 text-muted-foreground" />
          </CardHeader>
          <CardContent>
            {isLoading ? (
              <Skeleton className="h-7 w-16" />
            ) : (
              <>
                <div className="text-2xl font-semibold tabular-nums">{data?.totalFiles ?? 0}</div>
                <p className="mt-1 text-xs text-muted-foreground tabular-nums">
                  {data?.starredCount ?? 0} starred items
                </p>
              </>
            )}
          </CardContent>
        </Card>

        <Card>
          <CardHeader className="flex flex-row items-center justify-between space-y-0 pb-2">
            <CardTitle className="text-xs font-medium uppercase tracking-wider text-muted-foreground">
              Total Folders
            </CardTitle>
            <Folder className="h-4 w-4 text-muted-foreground" />
          </CardHeader>
          <CardContent>
            {isLoading ? (
              <Skeleton className="h-7 w-16" />
            ) : (
              <>
                <div className="text-2xl font-semibold tabular-nums">{data?.totalFolders ?? 0}</div>
                <p className="mt-1 text-xs text-muted-foreground">Active directories</p>
              </>
            )}
          </CardContent>
        </Card>

        <Card>
          <CardHeader className="flex flex-row items-center justify-between space-y-0 pb-2">
            <CardTitle className="text-xs font-medium uppercase tracking-wider text-muted-foreground">
              Active Shares
            </CardTitle>
            <Share2 className="h-4 w-4 text-muted-foreground" />
          </CardHeader>
          <CardContent>
            {isLoading ? (
              <Skeleton className="h-7 w-16" />
            ) : (
              <>
                <div className="text-2xl font-semibold tabular-nums">{data?.activeSharesCount ?? 0}</div>
                <p className="mt-1 flex items-center gap-1.5 text-xs text-muted-foreground tabular-nums">
                  <Trash2 className="h-3 w-3" />
                  {data?.trashCount ?? 0} in trash
                </p>
              </>
            )}
          </CardContent>
        </Card>
      </div>

      {/* Content Split */}
      <div className="grid gap-6 lg:grid-cols-3">
        {/* Recent Uploads */}
        <Card className="lg:col-span-2">
          <CardHeader className="flex flex-row items-center justify-between space-y-0 border-b border-border pb-4">
            <div>
              <CardTitle className="text-base">Recent uploads</CardTitle>
              <CardDescription>Latest files added to your vault.</CardDescription>
            </div>
            <Button asChild variant="ghost" size="sm">
              <Link to="/files">
                <span>View all</span>
                <ArrowRight className="h-3.5 w-3.5" />
              </Link>
            </Button>
          </CardHeader>
          <CardContent className="p-0">
            {isLoading ? (
              <div className="space-y-3 p-6">
                {Array.from({ length: 4 }).map((_, i) => (
                  <Skeleton key={i} className="h-10 w-full" />
                ))}
              </div>
            ) : !data?.recentFiles.length ? (
              <div className="flex flex-col items-center justify-center gap-2 py-12 text-center">
                <File className="h-6 w-6 text-muted-foreground" />
                <p className="text-sm font-medium">No files yet</p>
                <p className="text-xs text-muted-foreground">Upload your first file to get started.</p>
                <Button size="sm" variant="outline" className="mt-2" onClick={() => navigate("/files?action=upload")}>
                  Upload files
                </Button>
              </div>
            ) : (
              <div className="divide-y divide-border">
                {data.recentFiles.map((file) => (
                  <button
                    key={file.id}
                    type="button"
                    onClick={() => navigate(file.folderId ? `/files/${file.folderId}` : "/files")}
                    className="flex w-full items-center justify-between gap-4 px-6 py-3 text-left transition-colors hover:bg-secondary/50 cursor-pointer"
                  >
                    <div className="flex min-w-0 items-center gap-3">
                      <div className="flex h-8 w-8 shrink-0 items-center justify-center rounded-md border border-border bg-background">
                        <FileTypeIcon category={file.category} />
                      </div>
                      <div className="min-w-0">
                        <p className="truncate text-sm font-medium">{file.originalName}</p>
                        <p className="text-xs text-muted-foreground">{CATEGORY_LABELS[file.category]}</p>
                      </div>
                    </div>
                    <div className="flex shrink-0 items-center gap-6 text-xs text-muted-foreground tabular-nums">
                      <span>{formatBytes(file.sizeBytes)}</span>
                      <span className="hidden sm:inline">{formatDate(file.createdAtUtc)}</span>
                    </div>
                  </button>
                ))}
              </div>
            )}
          </CardContent>
        </Card>

        {/* File Type Distribution */}
        <Card>
          <CardHeader className="border-b border-border pb-4">
            <CardTitle className="text-base">File distribution</CardTitle>
            <CardDescription>Storage breakdown by file category.</CardDescription>
          </CardHeader>
          <CardContent className="space-y-4 pt-5">
            {isLoading ? (
              <div className="space-y-3">
                {Array.from({ length: 4 }).map((_, i) => (
                  <Skeleton key={i} className="h-8 w-full" />
                ))}
              </div>
            ) : !data?.categoryBreakdown.length ? (
              <p className="py-8 text-center text-xs text-muted-foreground">
                No storage analytics yet.
              </p>
            ) : (
              <>
                {/* Monochrome stacked bar */}
                <div className="flex h-2.5 w-full overflow-hidden rounded-full bg-secondary">
                  {data.categoryBreakdown.map((item, idx) => {
                    const pct = data.usedBytes > 0 ? (item.totalBytes / data.usedBytes) * 100 : 0;
                    return (
                      <div
                        key={item.category}
                        className={BAR_SHADES[idx % BAR_SHADES.length]}
                        style={{ width: `${pct}%` }}
                        title={`${CATEGORY_LABELS[item.category]}: ${formatBytes(item.totalBytes)}`}
                      />
                    );
                  })}
                </div>

                <div className="space-y-3">
                  {data.categoryBreakdown.map((item, idx) => (
                    <div key={item.category} className="flex items-center justify-between text-sm">
                      <div className="flex items-center gap-2.5">
                        <span
                          className={`h-2.5 w-2.5 rounded-xs ${BAR_SHADES[idx % BAR_SHADES.length]}`}
                        />
                        <span className="font-medium">{CATEGORY_LABELS[item.category]}</span>
                        <span className="text-xs text-muted-foreground tabular-nums">
                          ({item.fileCount})
                        </span>
                      </div>
                      <span className="text-xs text-muted-foreground tabular-nums">
                        {formatBytes(item.totalBytes)}
                      </span>
                    </div>
                  ))}
                </div>

                <Button asChild variant="outline" size="sm" className="mt-2 w-full">
                  <Link to="/storage">View storage details</Link>
                </Button>
              </>
            )}
          </CardContent>
        </Card>
      </div>

      <CreateFolderDialog open={newFolderOpen} onOpenChange={setNewFolderOpen} />
    </div>
  );
}
