import { useEffect, useState } from "react";
import { Download, Loader2 } from "lucide-react";
import { toast } from "sonner";
import { FileTypeIcon } from "@/components/files/FileTypeIcon";
import { Button } from "@/components/ui/button";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { Separator } from "@/components/ui/separator";
import { extractApiErrorMessage } from "@/lib/api";
import { CATEGORY_LABELS, filesApi } from "@/lib/files";
import { formatBytes, formatDateTime } from "@/lib/utils";
import type { FileItemDto } from "@/types/api";

const PREVIEWABLE_TYPES = new Set([
  "image/jpeg",
  "image/png",
  "image/gif",
  "image/webp",
  "image/bmp",
  "image/avif",
  "application/pdf",
  "video/mp4",
  "video/webm",
  "audio/mpeg",
  "audio/wav",
  "audio/ogg",
  "audio/flac",
  "audio/aac",
  "audio/mp4",
]);

interface FilePreviewDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  file: FileItemDto | null;
}

export function FilePreviewDialog({ open, onOpenChange, file }: FilePreviewDialogProps) {
  const [objectUrl, setObjectUrl] = useState<string | null>(null);
  const [isLoading, setIsLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const canPreview = file ? PREVIEWABLE_TYPES.has(file.contentType.toLowerCase()) : false;

  useEffect(() => {
    if (!open || !file || !canPreview) {
      setObjectUrl(null);
      setError(null);
      setIsLoading(false);
      return;
    }

    const controller = new AbortController();
    let createdUrl: string | null = null;

    setIsLoading(true);
    setError(null);

    filesApi
      .downloadBlob(file.id, true, controller.signal)
      .then((blob) => {
        createdUrl = URL.createObjectURL(blob);
        setObjectUrl(createdUrl);
      })
      .catch((err) => {
        if (controller.signal.aborted) return;
        setError(extractApiErrorMessage(err, "Unable to load preview."));
      })
      .finally(() => {
        if (!controller.signal.aborted) setIsLoading(false);
      });

    return () => {
      controller.abort();
      if (createdUrl) URL.revokeObjectURL(createdUrl);
    };
  }, [open, file, canPreview]);

  if (!file) return null;

  const handleDownload = async () => {
    try {
      await filesApi.triggerDownload(file.id, file.originalName);
    } catch (err) {
      toast.error(extractApiErrorMessage(err, "Failed to download file."));
    }
  };

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="max-w-4xl">
        <DialogHeader className="pr-8">
          <DialogTitle className="flex items-center gap-2.5 truncate">
            <FileTypeIcon category={file.category} className="h-5 w-5" />
            <span className="truncate">{file.originalName}</span>
          </DialogTitle>
          <DialogDescription>
            {CATEGORY_LABELS[file.category]} • {formatBytes(file.sizeBytes)}
          </DialogDescription>
        </DialogHeader>

        <div className="grid gap-6 md:grid-cols-3">
          {/* Preview Pane */}
          <div className="flex min-h-[280px] items-center justify-center overflow-hidden rounded-md border border-border bg-secondary/30 p-3 md:col-span-2">
            {!canPreview ? (
              <div className="flex flex-col items-center gap-2 px-4 py-8 text-center">
                <FileTypeIcon category={file.category} className="h-8 w-8 text-muted-foreground" />
                <p className="text-sm font-medium">Preview unavailable</p>
                <p className="max-w-xs text-xs text-muted-foreground">
                  This file type is not rendered directly in the browser for security. Download it to open locally.
                </p>
              </div>
            ) : isLoading ? (
              <div className="flex items-center gap-2 text-xs text-muted-foreground">
                <Loader2 className="h-4 w-4 animate-spin" />
                <span>Loading preview…</span>
              </div>
            ) : error ? (
              <p className="text-xs text-muted-foreground">{error}</p>
            ) : objectUrl ? (
              file.contentType.startsWith("image/") ? (
                <img
                  src={objectUrl}
                  alt={file.originalName}
                  className="max-h-[420px] w-auto rounded-sm object-contain"
                />
              ) : file.contentType === "application/pdf" ? (
                <iframe
                  src={objectUrl}
                  title={file.originalName}
                  className="h-[440px] w-full rounded-sm bg-background"
                />
              ) : file.contentType.startsWith("video/") ? (
                <video src={objectUrl} controls className="max-h-[420px] w-full rounded-sm" />
              ) : file.contentType.startsWith("audio/") ? (
                <audio src={objectUrl} controls className="w-full max-w-md" />
              ) : null
            ) : null}
          </div>

          {/* File Metadata */}
          <div className="flex flex-col justify-between gap-4">
            <div className="space-y-3 text-xs">
              <h4 className="font-semibold uppercase tracking-wider text-muted-foreground">
                File Details
              </h4>
              <Separator />
              <dl className="space-y-2.5">
                <div>
                  <dt className="text-muted-foreground">Type</dt>
                  <dd className="mt-0.5 font-medium text-foreground">{file.contentType}</dd>
                </div>
                <div>
                  <dt className="text-muted-foreground">Size</dt>
                  <dd className="mt-0.5 font-medium text-foreground tabular-nums">
                    {formatBytes(file.sizeBytes)}
                  </dd>
                </div>
                <div>
                  <dt className="text-muted-foreground">Uploaded</dt>
                  <dd className="mt-0.5 font-medium text-foreground tabular-nums">
                    {formatDateTime(file.createdAtUtc)}
                  </dd>
                </div>
                <div>
                  <dt className="text-muted-foreground">Modified</dt>
                  <dd className="mt-0.5 font-medium text-foreground tabular-nums">
                    {formatDateTime(file.updatedAtUtc)}
                  </dd>
                </div>
                <div>
                  <dt className="text-muted-foreground">SHA-256 Checksum</dt>
                  <dd className="mt-0.5 break-all font-mono text-[11px] text-foreground/85">
                    {file.checksum}
                  </dd>
                </div>
              </dl>
            </div>

            <Button onClick={() => void handleDownload()} className="w-full">
              <Download className="h-4 w-4" />
              Download
            </Button>
          </div>
        </div>
      </DialogContent>
    </Dialog>
  );
}
