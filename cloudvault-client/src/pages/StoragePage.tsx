import { useQuery } from "@tanstack/react-query";
import { Link } from "react-router-dom";
import { HardDrive, Trash2 } from "lucide-react";
import { FileTypeIcon } from "@/components/files/FileTypeIcon";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { Skeleton } from "@/components/ui/skeleton";
import { CATEGORY_LABELS, dashboardApi } from "@/lib/files";
import { formatBytes } from "@/lib/utils";

export function StoragePage() {
  const { data, isLoading } = useQuery({
    queryKey: ["dashboard", "storage-usage"],
    queryFn: dashboardApi.getStorageUsage,
  });

  const activeBytes = Math.max(0, (data?.usedBytes ?? 0) - (data?.trashBytes ?? 0));
  const quotaBytes = data?.quotaBytes ?? 1;
  const activePct = Math.min(100, (activeBytes / quotaBytes) * 100);
  const trashPct = Math.min(100 - activePct, ((data?.trashBytes ?? 0) / quotaBytes) * 100);

  return (
    <div className="space-y-8">
      <div className="border-b border-border pb-6">
        <h1 className="text-2xl font-semibold tracking-tight">Storage</h1>
        <p className="mt-1 text-sm text-muted-foreground">
          Monitor your quota allocation across active files and trash.
        </p>
      </div>

      <Card>
        <CardHeader className="flex flex-row items-start justify-between gap-4">
          <div>
            <CardTitle className="flex items-center gap-2 text-base">
              <HardDrive className="h-4 w-4" />
              Quota Overview
            </CardTitle>
            <CardDescription className="mt-1">
              Trash items continue counting toward your quota until permanently deleted.
            </CardDescription>
          </div>
          {data && data.trashBytes > 0 && (
            <Button asChild variant="outline" size="sm">
              <Link to="/trash">
                <Trash2 className="h-3.5 w-3.5" />
                <span>Manage trash</span>
              </Link>
            </Button>
          )}
        </CardHeader>
        <CardContent className="space-y-5">
          {isLoading ? (
            <Skeleton className="h-16 w-full" />
          ) : (
            <>
              <div className="flex flex-wrap items-baseline justify-between gap-2">
                <div className="text-3xl font-semibold tracking-tight tabular-nums">
                  {formatBytes(data?.usedBytes ?? 0)}
                  <span className="ml-2 text-sm font-normal text-muted-foreground">
                    of {formatBytes(data?.quotaBytes ?? 0)} used
                  </span>
                </div>
                <span className="text-sm font-medium tabular-nums">
                  {data?.usagePercentage ?? 0}%
                </span>
              </div>

              <div className="flex h-3 w-full overflow-hidden rounded-full bg-secondary">
                <div
                  className="bg-foreground transition-all duration-300"
                  style={{ width: `${activePct}%` }}
                  title={`Active files: ${formatBytes(activeBytes)}`}
                />
                <div
                  className="bg-foreground/35 transition-all duration-300"
                  style={{ width: `${trashPct}%` }}
                  title={`Trash: ${formatBytes(data?.trashBytes ?? 0)}`}
                />
              </div>

              <div className="grid gap-4 pt-2 sm:grid-cols-3">
                <div className="rounded-md border border-border p-3">
                  <div className="flex items-center gap-2 text-xs text-muted-foreground">
                    <span className="h-2 w-2 rounded-xs bg-foreground" />
                    Active files
                  </div>
                  <p className="mt-1 text-lg font-semibold tabular-nums">{formatBytes(activeBytes)}</p>
                </div>
                <div className="rounded-md border border-border p-3">
                  <div className="flex items-center gap-2 text-xs text-muted-foreground">
                    <span className="h-2 w-2 rounded-xs bg-foreground/35" />
                    Trash
                  </div>
                  <p className="mt-1 text-lg font-semibold tabular-nums">
                    {formatBytes(data?.trashBytes ?? 0)}
                  </p>
                </div>
                <div className="rounded-md border border-border p-3">
                  <div className="flex items-center gap-2 text-xs text-muted-foreground">
                    <span className="h-2 w-2 rounded-xs border border-border bg-secondary" />
                    Available
                  </div>
                  <p className="mt-1 text-lg font-semibold tabular-nums">
                    {formatBytes(data?.availableBytes ?? 0)}
                  </p>
                </div>
              </div>
            </>
          )}
        </CardContent>
      </Card>

      <Card>
        <CardHeader className="border-b border-border pb-4">
          <CardTitle className="text-base">Breakdown by file type</CardTitle>
          <CardDescription>Active files grouped by category.</CardDescription>
        </CardHeader>
        <CardContent className="p-0">
          {isLoading ? (
            <div className="space-y-3 p-6">
              <Skeleton className="h-10 w-full" />
              <Skeleton className="h-10 w-full" />
            </div>
          ) : !data?.byCategory.length ? (
            <p className="py-10 text-center text-sm text-muted-foreground">No active files stored yet.</p>
          ) : (
            <div className="divide-y divide-border">
              {data.byCategory.map((item) => {
                const pct = data.usedBytes > 0 ? Math.round((item.totalBytes / data.usedBytes) * 100) : 0;
                return (
                  <div key={item.category} className="flex items-center justify-between gap-4 px-6 py-3.5">
                    <div className="flex items-center gap-3">
                      <FileTypeIcon category={item.category} />
                      <span className="text-sm font-medium">{CATEGORY_LABELS[item.category]}</span>
                    </div>
                    <div className="flex items-center gap-6 text-xs text-muted-foreground tabular-nums">
                      <span>{item.fileCount} files</span>
                      <span className="w-12 text-right">{pct}%</span>
                      <span className="w-20 text-right font-medium text-foreground">
                        {formatBytes(item.totalBytes)}
                      </span>
                    </div>
                  </div>
                );
              })}
            </div>
          )}
        </CardContent>
      </Card>
    </div>
  );
}
