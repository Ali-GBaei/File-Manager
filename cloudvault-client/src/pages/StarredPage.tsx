import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useNavigate } from "react-router-dom";
import { Star } from "lucide-react";
import { toast } from "sonner";
import { FileTypeIcon, FolderIcon } from "@/components/files/FileTypeIcon";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Skeleton } from "@/components/ui/skeleton";
import { extractApiErrorMessage } from "@/lib/api";
import { CATEGORY_LABELS, filesApi, foldersApi } from "@/lib/files";
import { formatBytes, formatDate } from "@/lib/utils";

export function StarredPage() {
  const navigate = useNavigate();
  const queryClient = useQueryClient();

  const foldersQuery = useQuery({
    queryKey: ["folders", "starred"],
    queryFn: () => foldersApi.list({ starredOnly: true }),
  });

  const filesQuery = useQuery({
    queryKey: ["files", "starred"],
    queryFn: () => filesApi.list({ starredOnly: true, pageSize: 50 }),
  });

  const unstarFile = useMutation({
    mutationFn: (id: string) => filesApi.setStarred(id, false),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ["files"] });
      void queryClient.invalidateQueries({ queryKey: ["dashboard"] });
    },
    onError: (err) => toast.error(extractApiErrorMessage(err)),
  });

  const unstarFolder = useMutation({
    mutationFn: (id: string) => foldersApi.setStarred(id, false),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ["folders"] });
      void queryClient.invalidateQueries({ queryKey: ["dashboard"] });
    },
    onError: (err) => toast.error(extractApiErrorMessage(err)),
  });

  const isLoading = foldersQuery.isLoading || filesQuery.isLoading;
  const folders = foldersQuery.data ?? [];
  const files = filesQuery.data?.items ?? [];

  return (
    <div className="space-y-6">
      <div className="border-b border-border pb-5">
        <h1 className="text-2xl font-semibold tracking-tight">Starred</h1>
        <p className="mt-1 text-sm text-muted-foreground">Your pinned folders and files.</p>
      </div>

      <Card>
        <CardContent className="p-0">
          {isLoading ? (
            <div className="space-y-3 p-6">
              {Array.from({ length: 4 }).map((_, i) => (
                <Skeleton key={i} className="h-11 w-full" />
              ))}
            </div>
          ) : folders.length === 0 && files.length === 0 ? (
            <div className="flex flex-col items-center justify-center gap-2 py-16 text-center">
              <Star className="h-6 w-6 text-muted-foreground" />
              <p className="text-sm font-medium">No starred items</p>
              <p className="text-xs text-muted-foreground">
                Star important files and folders for quick access here.
              </p>
            </div>
          ) : (
            <div className="divide-y divide-border">
              {folders.map((folder) => (
                <div
                  key={folder.id}
                  className="flex items-center justify-between gap-4 px-5 py-3 transition-colors hover:bg-secondary/40"
                >
                  <button
                    type="button"
                    onClick={() => navigate(`/files/${folder.id}`)}
                    className="flex min-w-0 flex-1 items-center gap-3 text-left cursor-pointer"
                  >
                    <div className="flex h-8 w-8 shrink-0 items-center justify-center rounded-md border border-border bg-secondary/40">
                      <FolderIcon />
                    </div>
                    <div className="min-w-0">
                      <p className="truncate text-sm font-medium">{folder.name}</p>
                      <p className="text-xs text-muted-foreground">Folder</p>
                    </div>
                  </button>
                  <Button
                    variant="ghost"
                    size="icon-sm"
                    onClick={() => unstarFolder.mutate(folder.id)}
                    aria-label="Unstar folder"
                  >
                    <Star className="h-4 w-4 fill-foreground text-foreground" />
                  </Button>
                </div>
              ))}

              {files.map((file) => (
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
                      onClick={() => unstarFile.mutate(file.id)}
                      aria-label="Unstar file"
                    >
                      <Star className="h-4 w-4 fill-foreground text-foreground" />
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
