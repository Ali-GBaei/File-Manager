import { useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { Loader2, RotateCcw, Trash2 } from "lucide-react";
import { toast } from "sonner";
import { FileTypeIcon, FolderIcon } from "@/components/files/FileTypeIcon";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { Skeleton } from "@/components/ui/skeleton";
import { extractApiErrorMessage } from "@/lib/api";
import { trashApi } from "@/lib/features";
import { formatBytes, formatDate } from "@/lib/utils";
import { TargetEntityTypeMap, type TrashItemDto } from "@/types/api";

export function TrashPage() {
  const queryClient = useQueryClient();
  const [confirmEmptyOpen, setConfirmEmptyOpen] = useState(false);
  const [deleteTarget, setDeleteTarget] = useState<TrashItemDto | null>(null);

  const { data, isLoading } = useQuery({
    queryKey: ["trash"],
    queryFn: trashApi.list,
  });

  const invalidate = () => {
    void queryClient.invalidateQueries({ queryKey: ["trash"] });
    void queryClient.invalidateQueries({ queryKey: ["files"] });
    void queryClient.invalidateQueries({ queryKey: ["folders"] });
    void queryClient.invalidateQueries({ queryKey: ["folder"] });
    void queryClient.invalidateQueries({ queryKey: ["dashboard"] });
  };

  const restoreMutation = useMutation({
    mutationFn: (id: string) => trashApi.restore(id),
    onSuccess: (res) => {
      invalidate();
      toast.success(`Restored ${res.restoredFolders} folder(s) and ${res.restoredFiles} file(s).`);
    },
    onError: (err) => toast.error(extractApiErrorMessage(err, "Failed to restore item.")),
  });

  const permanentDeleteMutation = useMutation({
    mutationFn: (id: string) => trashApi.permanentlyDelete(id),
    onSuccess: (res) => {
      invalidate();
      setDeleteTarget(null);
      toast.success(`Permanently deleted. Reclaimed ${formatBytes(res.reclaimedBytes)}.`);
    },
    onError: (err) => toast.error(extractApiErrorMessage(err, "Failed to delete item.")),
  });

  const emptyMutation = useMutation({
    mutationFn: () => trashApi.empty(),
    onSuccess: (res) => {
      invalidate();
      setConfirmEmptyOpen(false);
      toast.success(`Trash emptied. Reclaimed ${formatBytes(res.reclaimedBytes)}.`);
    },
    onError: (err) => toast.error(extractApiErrorMessage(err, "Failed to empty trash.")),
  });

  return (
    <div className="space-y-6">
      <div className="flex flex-col justify-between gap-4 border-b border-border pb-5 sm:flex-row sm:items-end">
        <div>
          <h1 className="text-2xl font-semibold tracking-tight">Trash</h1>
          <p className="mt-1 text-sm text-muted-foreground">
            Deleted items are retained for 30 days before automatic permanent removal.
          </p>
        </div>

        {data && data.length > 0 && (
          <Button variant="outline" size="sm" onClick={() => setConfirmEmptyOpen(true)}>
            <Trash2 className="h-3.5 w-3.5" />
            Empty trash
          </Button>
        )}
      </div>

      <Card className="overflow-hidden">
        <CardContent className="p-0">
          {isLoading ? (
            <div className="space-y-3 p-6">
              {Array.from({ length: 4 }).map((_, i) => (
                <Skeleton key={i} className="h-12 w-full" />
              ))}
            </div>
          ) : !data?.length ? (
            <div className="flex flex-col items-center justify-center gap-2 py-16 text-center">
              <Trash2 className="h-6 w-6 text-muted-foreground" />
              <p className="text-sm font-medium">Trash is empty</p>
              <p className="text-xs text-muted-foreground">Items you delete will appear here for 30 days.</p>
            </div>
          ) : (
            <div className="overflow-x-auto">
              <table className="w-full text-left text-sm">
                <thead className="border-b border-border bg-secondary/40 text-xs uppercase tracking-wider text-muted-foreground">
                  <tr>
                    <th className="px-5 py-2.5 font-medium">Name</th>
                    <th className="hidden px-4 py-2.5 font-medium sm:table-cell">Size</th>
                    <th className="hidden px-4 py-2.5 font-medium md:table-cell">Deleted</th>
                    <th className="hidden px-4 py-2.5 font-medium lg:table-cell">Auto-purge</th>
                    <th className="px-5 py-2.5 text-right font-medium">Actions</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-border">
                  {data.map((item) => (
                    <tr key={item.id} className="hover:bg-secondary/30">
                      <td className="px-5 py-3">
                        <div className="flex items-center gap-2.5">
                          {item.itemType === TargetEntityTypeMap.Folder ? (
                            <FolderIcon />
                          ) : item.category ? (
                            <FileTypeIcon category={item.category} />
                          ) : null}
                          <span className="max-w-[240px] truncate font-medium">{item.name}</span>
                        </div>
                      </td>
                      <td className="hidden px-4 py-3 text-xs text-muted-foreground tabular-nums sm:table-cell">
                        {item.sizeBytes !== null ? formatBytes(item.sizeBytes) : "—"}
                      </td>
                      <td className="hidden px-4 py-3 text-xs text-muted-foreground tabular-nums md:table-cell">
                        {formatDate(item.deletedAtUtc)}
                      </td>
                      <td className="hidden px-4 py-3 text-xs text-muted-foreground tabular-nums lg:table-cell">
                        {formatDate(item.expiresAtUtc)}
                      </td>
                      <td className="px-5 py-3 text-right">
                        <div className="inline-flex items-center gap-1.5">
                          <Button
                            variant="outline"
                            size="sm"
                            disabled={restoreMutation.isPending}
                            onClick={() => restoreMutation.mutate(item.id)}
                          >
                            <RotateCcw className="h-3.5 w-3.5" />
                            Restore
                          </Button>
                          <Button
                            variant="ghost"
                            size="icon-sm"
                            onClick={() => setDeleteTarget(item)}
                            aria-label="Delete permanently"
                            title="Delete permanently"
                          >
                            <Trash2 className="h-4 w-4" />
                          </Button>
                        </div>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </CardContent>
      </Card>

      {/* Confirm Permanent Delete */}
      <Dialog open={deleteTarget !== null} onOpenChange={(o) => !o && setDeleteTarget(null)}>
        <DialogContent className="max-w-md">
          <DialogHeader>
            <DialogTitle>Delete permanently?</DialogTitle>
            <DialogDescription>
              &ldquo;{deleteTarget?.name}&rdquo; will be removed forever and cannot be recovered.
            </DialogDescription>
          </DialogHeader>
          <DialogFooter>
            <Button variant="outline" onClick={() => setDeleteTarget(null)}>
              Cancel
            </Button>
            <Button
              disabled={permanentDeleteMutation.isPending}
              onClick={() => deleteTarget && permanentDeleteMutation.mutate(deleteTarget.id)}
            >
              {permanentDeleteMutation.isPending && <Loader2 className="h-4 w-4 animate-spin" />}
              Delete forever
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>

      {/* Confirm Empty Trash */}
      <Dialog open={confirmEmptyOpen} onOpenChange={setConfirmEmptyOpen}>
        <DialogContent className="max-w-md">
          <DialogHeader>
            <DialogTitle>Empty trash?</DialogTitle>
            <DialogDescription>
              All items in Trash will be permanently deleted and their storage quota will be reclaimed immediately.
            </DialogDescription>
          </DialogHeader>
          <DialogFooter>
            <Button variant="outline" onClick={() => setConfirmEmptyOpen(false)}>
              Cancel
            </Button>
            <Button disabled={emptyMutation.isPending} onClick={() => emptyMutation.mutate()}>
              {emptyMutation.isPending && <Loader2 className="h-4 w-4 animate-spin" />}
              Empty trash
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </div>
  );
}
