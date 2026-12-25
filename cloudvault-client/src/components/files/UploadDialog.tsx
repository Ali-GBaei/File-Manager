import { useCallback, useRef, useState, type DragEvent } from "react";
import { useQueryClient } from "@tanstack/react-query";
import axios from "axios";
import { AlertCircle, CheckCircle2, FileUp, Loader2, Upload, X } from "lucide-react";
import { Button } from "@/components/ui/button";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { extractApiErrorMessage } from "@/lib/api";
import { filesApi } from "@/lib/files";
import { cn, formatBytes } from "@/lib/utils";

type UploadStatus = "pending" | "uploading" | "success" | "error" | "cancelled";

interface UploadEntry {
  id: string;
  file: File;
  progress: number;
  status: UploadStatus;
  error?: string;
}

interface UploadDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  folderId?: string | null;
}

export function UploadDialog({ open, onOpenChange, folderId = null }: UploadDialogProps) {
  const queryClient = useQueryClient();
  const inputRef = useRef<HTMLInputElement>(null);
  const controllersRef = useRef<Map<string, AbortController>>(new Map());
  const [entries, setEntries] = useState<UploadEntry[]>([]);
  const [isDragging, setIsDragging] = useState(false);

  const updateEntry = useCallback((id: string, patch: Partial<UploadEntry>) => {
    setEntries((prev) => prev.map((item) => (item.id === id ? { ...item, ...patch } : item)));
  }, []);

  const invalidate = useCallback(() => {
    void queryClient.invalidateQueries({ queryKey: ["files"] });
    void queryClient.invalidateQueries({ queryKey: ["folders"] });
    void queryClient.invalidateQueries({ queryKey: ["folder"] });
    void queryClient.invalidateQueries({ queryKey: ["dashboard"] });
  }, [queryClient]);

  const startUpload = useCallback(
    async (entry: UploadEntry) => {
      const controller = new AbortController();
      controllersRef.current.set(entry.id, controller);
      updateEntry(entry.id, { status: "uploading", progress: 0, error: undefined });

      try {
        await filesApi.upload(
          entry.file,
          folderId,
          (percent) => updateEntry(entry.id, { progress: percent }),
          controller.signal,
        );
        updateEntry(entry.id, { status: "success", progress: 100 });
        invalidate();
      } catch (err) {
        if (axios.isCancel(err) || (err instanceof DOMException && err.name === "AbortError")) {
          updateEntry(entry.id, { status: "cancelled", error: "Upload cancelled." });
        } else {
          updateEntry(entry.id, {
            status: "error",
            error: extractApiErrorMessage(err, "Upload failed."),
          });
        }
      } finally {
        controllersRef.current.delete(entry.id);
      }
    },
    [folderId, invalidate, updateEntry],
  );

  const enqueueFiles = useCallback(
    (fileList: FileList | null) => {
      if (!fileList || fileList.length === 0) return;

      const newEntries: UploadEntry[] = Array.from(fileList).map((file) => ({
        id: `${file.name}-${file.size}-${crypto.randomUUID()}`,
        file,
        progress: 0,
        status: "pending",
      }));

      setEntries((prev) => [...newEntries, ...prev]);
      newEntries.forEach((entry) => {
        void startUpload(entry);
      });
    },
    [startUpload],
  );

  const handleCancel = (id: string) => {
    controllersRef.current.get(id)?.abort();
  };

  const handleDrop = (e: DragEvent<HTMLDivElement>) => {
    e.preventDefault();
    setIsDragging(false);
    enqueueFiles(e.dataTransfer.files);
  };

  const handleClose = (nextOpen: boolean) => {
    if (!nextOpen) {
      // Cancel nothing silently? Keep active state cleared only on explicit Done/Close when idle.
      const hasActive = entries.some((e) => e.status === "uploading");
      if (!hasActive) {
        setEntries([]);
      }
    }
    onOpenChange(nextOpen);
  };

  const activeCount = entries.filter((e) => e.status === "uploading").length;

  return (
    <Dialog open={open} onOpenChange={handleClose}>
      <DialogContent className="max-w-xl">
        <DialogHeader>
          <DialogTitle>Upload files</DialogTitle>
          <DialogDescription>
            Drag and drop files here or browse from your device. Files are streamed and validated server-side.
          </DialogDescription>
        </DialogHeader>

        <div
          onDragOver={(e) => {
            e.preventDefault();
            setIsDragging(true);
          }}
          onDragLeave={() => setIsDragging(false)}
          onDrop={handleDrop}
          onClick={() => inputRef.current?.click()}
          role="button"
          tabIndex={0}
          onKeyDown={(e) => {
            if (e.key === "Enter" || e.key === " ") inputRef.current?.click();
          }}
          className={cn(
            "flex flex-col items-center justify-center gap-2 rounded-lg border border-dashed px-6 py-10 text-center transition-colors cursor-pointer",
            isDragging
              ? "border-foreground bg-secondary"
              : "border-border bg-secondary/20 hover:border-foreground/50 hover:bg-secondary/40",
          )}
        >
          <div className="flex h-10 w-10 items-center justify-center rounded-md border border-border bg-background">
            <FileUp className="h-5 w-5 text-foreground" />
          </div>
          <p className="text-sm font-medium">Drop files to upload, or click to select</p>
          <p className="text-xs text-muted-foreground">Multiple files supported • Max 100 MB per file</p>
          <input
            ref={inputRef}
            type="file"
            multiple
            className="hidden"
            onChange={(e) => {
              enqueueFiles(e.target.files);
              e.target.value = "";
            }}
          />
        </div>

        {entries.length > 0 && (
          <div className="max-h-64 space-y-2.5 overflow-y-auto pr-1">
            {entries.map((entry) => (
              <div
                key={entry.id}
                className="space-y-2 rounded-md border border-border bg-background p-3"
              >
                <div className="flex items-start justify-between gap-3">
                  <div className="min-w-0 flex-1">
                    <p className="truncate text-sm font-medium">{entry.file.name}</p>
                    <p className="text-xs text-muted-foreground tabular-nums">
                      {formatBytes(entry.file.size)}
                      {entry.status === "uploading" && ` • ${entry.progress}%`}
                      {entry.status === "success" && " • Uploaded"}
                    </p>
                  </div>

                  <div className="flex shrink-0 items-center gap-1">
                    {entry.status === "uploading" && (
                      <>
                        <Loader2 className="h-4 w-4 animate-spin text-muted-foreground" />
                        <Button
                          variant="ghost"
                          size="icon-sm"
                          onClick={() => handleCancel(entry.id)}
                          aria-label="Cancel upload"
                          title="Cancel upload"
                        >
                          <X className="h-3.5 w-3.5" />
                        </Button>
                      </>
                    )}
                    {entry.status === "success" && <CheckCircle2 className="h-4 w-4 text-foreground" />}
                    {(entry.status === "error" || entry.status === "cancelled") && (
                      <AlertCircle className="h-4 w-4 text-muted-foreground" />
                    )}
                  </div>
                </div>

                {(entry.status === "uploading" || entry.status === "pending") && (
                  <div className="h-1 w-full overflow-hidden rounded-full bg-secondary">
                    <div
                      className="h-full bg-foreground transition-all duration-150"
                      style={{ width: `${entry.progress}%` }}
                    />
                  </div>
                )}

                {entry.error && (
                  <p className="text-xs text-muted-foreground">{entry.error}</p>
                )}
              </div>
            ))}
          </div>
        )}

        <DialogFooter className="flex items-center justify-between sm:justify-between">
          <div className="text-xs text-muted-foreground">
            {activeCount > 0 ? `Uploading ${activeCount} file(s)...` : `${entries.length} item(s)`}
          </div>
          <div className="flex items-center gap-2">
            {entries.length > 0 && activeCount === 0 && (
              <Button variant="ghost" size="sm" onClick={() => setEntries([])}>
                Clear
              </Button>
            )}
            <Button variant="outline" size="sm" onClick={() => handleClose(false)}>
              {activeCount > 0 ? "Hide" : "Done"}
            </Button>
          </div>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}

export { Upload };
