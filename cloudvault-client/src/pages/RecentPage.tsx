import { useQuery, useMutation, useQueryClient } from "@tanstack/react-query";
import { useNavigate } from "react-router-dom";
import { Clock, Star } from "lucide-react";
import { toast } from "sonner";
import { FileTypeIcon } from "@/components/files/FileTypeIcon";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Skeleton } from "@/components/ui/skeleton";
import { extractApiErrorMessage } from "@/lib/api";
import { CATEGORY_LABELS, filesApi } from "@/lib/files";
import { formatBytes, formatDate } from "@/lib/utils";

export function RecentPage() {
  const navigate = useNavigate();
  const queryClient = useQueryClient();

  const { data, isLoading } = useQuery({
    queryKey: ["files", "recent"],
    queryFn: () => filesApi.list({ recentOnly: true, sortBy: "updatedAt", sortDescending: true, pageSize: 30 }),
  });

  const starMutation = useMutation({
    mutationFn: ({ id, isStarred }: { id: string; isStarred: boolean }) =>
      filesApi.setStarred(id, isStarred),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ["files"] });
      void queryClient.invalidateQueries({ queryKey: ["dashboard"] });
    },
    onError: (err) => toast.error(extractApiErrorMessage(err)),
  });

  return (
    <div className="space-y-6">
      <div className="border-b border-border pb-5">
        <h1 className="text-2xl font-semibold tracking-tight">Recent</h1>
        <p className="mt-1 text-sm text-muted-foreground">Recently uploaded and modified files.</p>
      </div>

      <Card>
        <CardContent className="p-0">
          {isLoading ? (
            <div className="space-y-3 p-6">
              {Array.from({ length: 5 }).map((_, i) => (
                <Skeleton key={i} className="h-11 w-full" />
              ))}
            </div>
          ) : !data?.items.length ? (
            <div className="flex flex-col items-center justify-center gap-2 py-16 text-center">
              <Clock className="h-6 w-6 text-muted-foreground" />
              <p className="text-sm font-medium">No recent files</p>
              <p className="text-xs text-muted-foreground">Files you upload will appear here.</p>
            </div>
          ) : (
            <div className="divide-y divide-border">
              {data.items.map((file) => (
                <div
                  key={file.id}
                  className="flex items-center justify-between gap-4 px-5 py-3 transition-colors hover:bg-secondary/40"
                >
                  <button
                    type="button"
                    onClick={() => navigate(file.folderId ? `/files/${file.folderId}` : "/files")}
                    className="flex min-w-0 flex-1 items-center gap-3 text-left cursor-pointer"
                  >
                    <div className="flex h-8 w-8 shrink-0 items-center justify-center rounded-md border border-border bg-background">
                      <FileTypeIcon category={file.category} />
                    </div>
                    <div className="min-w-0">
                      <p className="truncate text-sm font-medium">{file.originalName}</p>
                      <p className="text-xs text-muted-foreground">{CATEGORY_LABELS[file.category]}</p>
                    </div>
                  </button>

                  <div className="flex shrink-0 items-center gap-4 text-xs text-muted-foreground tabular-nums">
                    <span className="hidden sm:inline">{formatBytes(file.sizeBytes)}</span>
                    <span className="hidden md:inline">{formatDate(file.updatedAtUtc)}</span>
                    <Button
                      variant="ghost"
                      size="icon-sm"
                      onClick={() => starMutation.mutate({ id: file.id, isStarred: !file.isStarred })}
                      aria-label={file.isStarred ? "Unstar file" : "Star file"}
                    >
                      <Star className={`h-4 w-4 ${file.isStarred ? "fill-foreground text-foreground" : ""}`} />
                    </Button>
                  </div>
                </div>
              ))}
            </div>
          )}
        </CardContent>
      </Card>
    </div>
  );
}
