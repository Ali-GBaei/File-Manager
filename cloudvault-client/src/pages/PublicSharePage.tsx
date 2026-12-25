import { useEffect, useState } from "react";
import { useParams } from "react-router-dom";
import { Download, Eye, Loader2, Lock } from "lucide-react";
import { toast } from "sonner";
import { BrandLogo } from "@/components/common/BrandLogo";
import { FileTypeIcon } from "@/components/files/FileTypeIcon";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { extractApiErrorMessage } from "@/lib/api";
import { sharesApi, type PublicShareInfoDto } from "@/lib/features";
import { formatBytes, formatDateTime } from "@/lib/utils";
import { SharePermissionMap } from "@/types/api";

export function PublicSharePage() {
  const { token = "" } = useParams<{ token: string }>();
  const [info, setInfo] = useState<PublicShareInfoDto | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [password, setPassword] = useState("");
  const [busy, setBusy] = useState(false);
  const [previewUrl, setPreviewUrl] = useState<string | null>(null);

  useEffect(() => {
    let active = true;
    setLoading(true);
    setError(null);

    sharesApi
      .getPublicInfo(token)
      .then((data) => {
        if (active) setInfo(data);
      })
      .catch((err) => {
        if (active) setError(extractApiErrorMessage(err, "This share link is invalid or unavailable."));
      })
      .finally(() => {
        if (active) setLoading(false);
      });

    return () => {
      active = false;
    };
  }, [token]);

  useEffect(() => {
    return () => {
      if (previewUrl) URL.revokeObjectURL(previewUrl);
    };
  }, [previewUrl]);

  const handleAccess = async (download: boolean) => {
    if (!info) return;
    setBusy(true);
    try {
      const blob = await sharesApi.accessPublicBlob(token, password || null, download);
      const url = URL.createObjectURL(blob);

      if (download) {
        const a = document.createElement("a");
        a.href = url;
        a.download = info.fileName;
        document.body.appendChild(a);
        a.click();
        a.remove();
        window.setTimeout(() => URL.revokeObjectURL(url), 1000);
      } else {
        if (previewUrl) URL.revokeObjectURL(previewUrl);
        setPreviewUrl(url);
      }
    } catch (err) {
      toast.error(extractApiErrorMessage(err, "Unable to access file."));
    } finally {
      setBusy(false);
    }
  };

  const canDownload = info?.permission === SharePermissionMap.ReadAndDownload;
  const canInlinePreview = info
    ? info.contentType.startsWith("image/") ||
      info.contentType === "application/pdf" ||
      info.contentType.startsWith("video/") ||
      info.contentType.startsWith("audio/")
    : false;

  return (
    <div className="flex min-h-screen flex-col items-center justify-center bg-background px-4 py-12">
      <div className="mb-8">
        <BrandLogo />
      </div>

      <Card className="w-full max-w-xl">
        {loading ? (
          <CardContent className="flex items-center justify-center gap-2 py-16 text-sm text-muted-foreground">
            <Loader2 className="h-4 w-4 animate-spin" />
            Loading shared file…
          </CardContent>
        ) : error || !info ? (
          <CardHeader className="text-center">
            <CardTitle>Link unavailable</CardTitle>
            <CardDescription>{error ?? "This share link could not be found."}</CardDescription>
          </CardHeader>
        ) : (
          <>
            <CardHeader className="space-y-2 border-b border-border">
              <CardTitle className="flex items-center gap-2.5">
                <FileTypeIcon category={info.category} className="h-5 w-5" />
                <span className="truncate">{info.fileName}</span>
              </CardTitle>
              <CardDescription className="tabular-nums">
                {formatBytes(info.sizeBytes)} •{" "}
                {canDownload ? "Read & Download" : "Read-only preview"}
                {info.expiresAtUtc ? ` • Expires ${formatDateTime(info.expiresAtUtc)}` : ""}
              </CardDescription>
            </CardHeader>

            <CardContent className="space-y-4 pt-6">
              {info.requiresPassword && (
                <div className="space-y-1.5">
                  <Label htmlFor="public-share-password" className="flex items-center gap-1.5">
                    <Lock className="h-3.5 w-3.5" />
                    Password required
                  </Label>
                  <Input
                    id="public-share-password"
                    type="password"
                    value={password}
                    onChange={(e) => setPassword(e.target.value)}
                    placeholder="Enter share link password"
                  />
                </div>
              )}

              <div className="flex flex-wrap gap-2">
                {canInlinePreview && (
                  <Button variant="outline" disabled={busy} onClick={() => void handleAccess(false)}>
                    {busy ? <Loader2 className="h-4 w-4 animate-spin" /> : <Eye className="h-4 w-4" />}
                    Preview
                  </Button>
                )}
                {canDownload && (
                  <Button disabled={busy} onClick={() => void handleAccess(true)}>
                    {busy ? <Loader2 className="h-4 w-4 animate-spin" /> : <Download className="h-4 w-4" />}
                    Download
                  </Button>
                )}
              </div>

              {previewUrl && (
                <div className="overflow-hidden rounded-md border border-border bg-secondary/20 p-2">
                  {info.contentType.startsWith("image/") ? (
                    <img src={previewUrl} alt={info.fileName} className="mx-auto max-h-[420px]" />
                  ) : info.contentType === "application/pdf" ? (
                    <iframe src={previewUrl} title={info.fileName} className="h-[440px] w-full bg-background" />
                  ) : info.contentType.startsWith("video/") ? (
                    <video src={previewUrl} controls className="max-h-[420px] w-full" />
                  ) : info.contentType.startsWith("audio/") ? (
                    <audio src={previewUrl} controls className="w-full" />
                  ) : null}
                </div>
              )}
            </CardContent>
          </>
        )}
      </Card>
    </div>
  );
}
