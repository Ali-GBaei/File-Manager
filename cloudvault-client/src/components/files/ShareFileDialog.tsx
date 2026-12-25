import { useEffect, useState } from "react";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { Check, Copy, Link2, Loader2 } from "lucide-react";
import { toast } from "sonner";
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
import { sharesApi } from "@/lib/features";
import { SharePermissionMap, type FileItemDto, type SharePermission } from "@/types/api";

interface ShareFileDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  file: FileItemDto | null;
}

export function ShareFileDialog({ open, onOpenChange, file }: ShareFileDialogProps) {
  const queryClient = useQueryClient();
  const [permission, setPermission] = useState<SharePermission>(SharePermissionMap.ReadAndDownload);
  const [password, setPassword] = useState("");
  const [expiryDays, setExpiryDays] = useState("7");
  const [maxAccess, setMaxAccess] = useState("");
  const [createdUrl, setCreatedUrl] = useState<string | null>(null);
  const [copied, setCopied] = useState(false);

  useEffect(() => {
    if (open) {
      setPermission(SharePermissionMap.ReadAndDownload);
      setPassword("");
      setExpiryDays("7");
      setMaxAccess("");
      setCreatedUrl(null);
      setCopied(false);
    }
  }, [open, file]);

  const mutation = useMutation({
    mutationFn: () => {
      if (!file) throw new Error("No file selected");
      const days = Number(expiryDays);
      const expiresAtUtc =
        expiryDays !== "" && Number.isFinite(days) && days > 0
          ? new Date(Date.now() + days * 24 * 60 * 60 * 1000).toISOString()
          : null;
      const maxAccessCount = maxAccess.trim() ? Number(maxAccess) : null;

      return sharesApi.create({
        fileItemId: file.id,
        permission,
        password: password.trim() || null,
        expiresAtUtc,
        maxAccessCount: maxAccessCount && maxAccessCount > 0 ? maxAccessCount : null,
      });
    },
    onSuccess: (res) => {
      const shareUrl = `${window.location.origin}/s/${res.shareToken}`;
      setCreatedUrl(shareUrl);
      void queryClient.invalidateQueries({ queryKey: ["shares"] });
      void queryClient.invalidateQueries({ queryKey: ["dashboard"] });
      toast.success("Share link created.");
    },
    onError: (err) => toast.error(extractApiErrorMessage(err, "Failed to create share link.")),
  });

  const handleCopy = async () => {
    if (!createdUrl) return;
    await navigator.clipboard.writeText(createdUrl);
    setCopied(true);
    toast.success("Link copied to clipboard.");
    window.setTimeout(() => setCopied(false), 2000);
  };

  if (!file) return null;

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="max-w-md">
        <DialogHeader>
          <DialogTitle className="flex items-center gap-2">
            <Link2 className="h-4 w-4" />
            Share file
          </DialogTitle>
          <DialogDescription className="truncate">{file.originalName}</DialogDescription>
        </DialogHeader>

        {createdUrl ? (
          <div className="space-y-4">
            <div className="rounded-md border border-foreground/20 bg-secondary px-3 py-2.5 text-xs text-foreground">
              Save this link now. For security, CloudVault stores only a SHA-256 hash and will not show this raw URL again.
            </div>
            <div className="flex items-center gap-2">
              <Input readOnly value={createdUrl} className="font-mono text-xs" />
              <Button variant="outline" size="icon" onClick={() => void handleCopy()} aria-label="Copy link">
                {copied ? <Check className="h-4 w-4" /> : <Copy className="h-4 w-4" />}
              </Button>
            </div>
            <DialogFooter>
              <Button onClick={() => onOpenChange(false)}>Done</Button>
            </DialogFooter>
          </div>
        ) : (
          <div className="space-y-4">
            <div className="space-y-1.5">
              <Label htmlFor="share-perm">Permission</Label>
              <select
                id="share-perm"
                value={permission}
                onChange={(e) => setPermission(Number(e.target.value) as SharePermission)}
                className="flex h-9 w-full rounded-md border border-input bg-background px-3 text-sm focus-visible:outline-none focus-visible:ring-1 focus-visible:ring-ring"
              >
                <option value={SharePermissionMap.ReadAndDownload}>Read &amp; Download</option>
                <option value={SharePermissionMap.ReadOnly}>Read-only preview</option>
              </select>
            </div>

            <div className="space-y-1.5">
              <Label htmlFor="share-expiry">Expires in</Label>
              <select
                id="share-expiry"
                value={expiryDays}
                onChange={(e) => setExpiryDays(e.target.value)}
                className="flex h-9 w-full rounded-md border border-input bg-background px-3 text-sm focus-visible:outline-none focus-visible:ring-1 focus-visible:ring-ring"
              >
                <option value="1">1 day</option>
                <option value="7">7 days</option>
                <option value="30">30 days</option>
                <option value="">Never</option>
              </select>
            </div>

            <div className="space-y-1.5">
              <Label htmlFor="share-password">Password protection (optional)</Label>
              <Input
                id="share-password"
                type="password"
                value={password}
                onChange={(e) => setPassword(e.target.value)}
                placeholder="Min 4 characters"
              />
            </div>

            <div className="space-y-1.5">
              <Label htmlFor="share-max-access">Max access count (optional)</Label>
              <Input
                id="share-max-access"
                type="number"
                min={1}
                value={maxAccess}
                onChange={(e) => setMaxAccess(e.target.value)}
                placeholder="Unlimited"
              />
            </div>

            <DialogFooter>
              <Button variant="outline" onClick={() => onOpenChange(false)}>
                Cancel
              </Button>
              <Button onClick={() => mutation.mutate()} disabled={mutation.isPending}>
                {mutation.isPending && <Loader2 className="h-4 w-4 animate-spin" />}
                Create link
              </Button>
            </DialogFooter>
          </div>
        )}
      </DialogContent>
    </Dialog>
  );
}
