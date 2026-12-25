import { useEffect, useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { ChevronRight, Loader2 } from "lucide-react";
import { toast } from "sonner";
import { FolderIcon } from "@/components/files/FileTypeIcon";
import { Button } from "@/components/ui/button";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { extractApiErrorMessage } from "@/lib/api";
import { filesApi, foldersApi } from "@/lib/files";
import { cn } from "@/lib/utils";

export interface MoveCopyTarget {
  mode: "move" | "copy";
  entityType: "file" | "folder";
  id: string;
  name: string;
}

interface MoveCopyDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  target: MoveCopyTarget | null;
}

export function MoveCopyDialog({ open, onOpenChange, target }: MoveCopyDialogProps) {
  const queryClient = useQueryClient();
  const [browseParentId, setBrowseParentId] = useState<string | null>(null);
  const [trail, setTrail] = useState<{ id: string | null; name: string }[]>([
    { id: null, name: "My Files" },
  ]);
  const [selectedFolderId, setSelectedFolderId] = useState<string | null>(null);
  const [copyName, setCopyName] = useState("");

  useEffect(() => {
    if (open) {
      setBrowseParentId(null);
      setSelectedFolderId(null);
      setTrail([{ id: null, name: "My Files" }]);
      setCopyName("");
    }
  }, [open, target]);

  const foldersQuery = useQuery({
    queryKey: ["folders", "picker", browseParentId],
    queryFn: () => foldersApi.list({ parentFolderId: browseParentId }),
    enabled: open,
  });

  const mutation = useMutation({
    mutationFn: async () => {
      if (!target) throw new Error("No target selected");
      if (target.mode === "copy" && target.entityType === "file") {
        await filesApi.copy(target.id, selectedFolderId, copyName.trim() || undefined);
      } else if (target.entityType === "file") {
        await filesApi.move(target.id, selectedFolderId);
      } else {
        await foldersApi.move(target.id, selectedFolderId);
      }
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ["files"] });
      void queryClient.invalidateQueries({ queryKey: ["folders"] });
      void queryClient.invalidateQueries({ queryKey: ["folder"] });
      void queryClient.invalidateQueries({ queryKey: ["dashboard"] });
      toast.success(target?.mode === "copy" ? "File copied." : "Item moved.");
      onOpenChange(false);
    },
    onError: (err) =>
      toast.error(
        extractApiErrorMessage(
          err,
          target?.mode === "copy" ? "Failed to copy file." : "Failed to move item.",
        ),
      ),
  });

  const folders = (foldersQuery.data ?? []).filter(
    (f) => !(target?.entityType === "folder" && f.id === target.id),
  );

  const navigateTo = (id: string | null, name: string) => {
    setBrowseParentId(id);
    setSelectedFolderId(id);
    const existingIdx = trail.findIndex((t) => t.id === id);
    if (existingIdx >= 0) {
      setTrail(trail.slice(0, existingIdx + 1));
    } else {
      setTrail([...trail, { id, name }]);
    }
  };

  if (!target) return null;

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="max-w-md">
        <DialogHeader>
          <DialogTitle>
            {target.mode === "copy" ? "Copy" : "Move"} &ldquo;{target.name}&rdquo;
          </DialogTitle>
          <DialogDescription>Choose a destination folder.</DialogDescription>
        </DialogHeader>

        <div className="space-y-3">
          {/* Picker Breadcrumb */}
          <div className="flex flex-wrap items-center gap-1 rounded-md border border-border bg-secondary/40 px-3 py-2 text-xs">
            {trail.map((item, idx) => (
              <span key={item.id ?? "root"} className="inline-flex items-center gap-1">
                {idx > 0 && <ChevronRight className="h-3 w-3 text-muted-foreground" />}
                <button
                  type="button"
                  onClick={() => navigateTo(item.id, item.name)}
                  className={cn(
                    "hover:text-foreground cursor-pointer",
                    idx === trail.length - 1 ? "font-semibold text-foreground" : "text-muted-foreground",
                  )}
                >
                  {item.name}
                </button>
              </span>
            ))}
          </div>

          {/* Folder List */}
          <div className="max-h-56 overflow-y-auto rounded-md border border-border divide-y divide-border">
            {foldersQuery.isLoading ? (
              <div className="flex items-center justify-center py-8 text-xs text-muted-foreground">
                <Loader2 className="mr-2 h-3.5 w-3.5 animate-spin" />
                Loading folders…
              </div>
            ) : folders.length === 0 ? (
              <p className="py-8 text-center text-xs text-muted-foreground">
                No subfolders here. Click confirm to place in &ldquo;{trail[trail.length - 1].name}&rdquo;.
              </p>
            ) : (
              folders.map((folder) => (
                <button
                  key={folder.id}
                  type="button"
                  onClick={() => setSelectedFolderId(folder.id)}
                  onDoubleClick={() => navigateTo(folder.id, folder.name)}
                  className={cn(
                    "flex w-full items-center justify-between px-3 py-2.5 text-left text-sm transition-colors cursor-pointer",
                    selectedFolderId === folder.id
                      ? "bg-primary text-primary-foreground"
                      : "hover:bg-secondary/60",
                  )}
                >
                  <span className="flex min-w-0 items-center gap-2.5">
                    <FolderIcon
                      className={selectedFolderId === folder.id ? "text-primary-foreground" : ""}
                    />
                    <span className="truncate">{folder.name}</span>
                  </span>
                  <ChevronRight className="h-3.5 w-3.5 shrink-0 opacity-60" />
                </button>
              ))
            )}
          </div>

          {target.mode === "copy" && target.entityType === "file" && (
            <div className="space-y-1.5 pt-1">
              <Label htmlFor="copy-name">New name (optional)</Label>
              <Input
                id="copy-name"
                value={copyName}
                onChange={(e) => setCopyName(e.target.value)}
                placeholder={`${target.name} (auto-suffixed if blank)`}
              />
            </div>
          )}
        </div>

        <DialogFooter>
          <Button variant="outline" onClick={() => onOpenChange(false)}>
            Cancel
          </Button>
          <Button onClick={() => mutation.mutate()} disabled={mutation.isPending}>
            {mutation.isPending && <Loader2 className="h-4 w-4 animate-spin" />}
            {target.mode === "copy" ? "Copy here" : "Move here"}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
