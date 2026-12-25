import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { Ban, Link2, Lock } from "lucide-react";
import { toast } from "sonner";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Skeleton } from "@/components/ui/skeleton";
import { extractApiErrorMessage } from "@/lib/api";
import { sharesApi } from "@/lib/features";
import { formatDateTime } from "@/lib/utils";
import { SharePermissionMap } from "@/types/api";

export function SharedPage() {
  const queryClient = useQueryClient();

  const { data, isLoading } = useQuery({
    queryKey: ["shares"],
    queryFn: sharesApi.list,
  });

  const revokeMutation = useMutation({
    mutationFn: (id: string) => sharesApi.revoke(id),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ["shares"] });
      void queryClient.invalidateQueries({ queryKey: ["dashboard"] });
      toast.success("Share link revoked.");
    },
    onError: (err) => toast.error(extractApiErrorMessage(err)),
  });

  return (
    <div className="space-y-6">
      <div className="border-b border-border pb-5">
        <h1 className="text-2xl font-semibold tracking-tight">Shared</h1>
        <p className="mt-1 text-sm text-muted-foreground">
          Manage external shareable links, permissions, expiration dates, and revocation.
        </p>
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
              <Link2 className="h-6 w-6 text-muted-foreground" />
              <p className="text-sm font-medium">No share links yet</p>
              <p className="text-xs text-muted-foreground">
                Open My Files and choose Share from any file&apos;s menu to create a secure link.
              </p>
            </div>
          ) : (
            <div className="overflow-x-auto">
              <table className="w-full text-left text-sm">
                <thead className="border-b border-border bg-secondary/40 text-xs uppercase tracking-wider text-muted-foreground">
                  <tr>
                    <th className="px-5 py-2.5 font-medium">File</th>
                    <th className="px-4 py-2.5 font-medium">Permission</th>
                    <th className="hidden px-4 py-2.5 font-medium md:table-cell">Accesses</th>
                    <th className="hidden px-4 py-2.5 font-medium sm:table-cell">Expires</th>
                    <th className="px-4 py-2.5 font-medium">Status</th>
                    <th className="px-5 py-2.5 text-right font-medium">Action</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-border">
                  {data.map((share) => (
                    <tr key={share.id} className="hover:bg-secondary/30">
                      <td className="px-5 py-3">
                        <div className="flex items-center gap-2">
                          <span className="max-w-[240px] truncate font-medium">{share.fileName}</span>
                          {share.requiresPassword && (
                            <span title="Password protected">
                              <Lock className="h-3.5 w-3.5 text-muted-foreground" />
                            </span>
                          )}
                        </div>
                        <p className="font-mono text-[11px] text-muted-foreground">
                          {share.tokenPrefix}…
                        </p>
                      </td>
                      <td className="px-4 py-3 text-xs">
                        {share.permission === SharePermissionMap.ReadOnly
                          ? "Read-only"
                          : "Read & Download"}
                      </td>
                      <td className="hidden px-4 py-3 text-xs text-muted-foreground tabular-nums md:table-cell">
                        {share.accessCount}
                        {share.maxAccessCount ? ` / ${share.maxAccessCount}` : ""}
                      </td>
                      <td className="hidden px-4 py-3 text-xs text-muted-foreground tabular-nums sm:table-cell">
                        {share.expiresAtUtc ? formatDateTime(share.expiresAtUtc) : "Never"}
                      </td>
                      <td className="px-4 py-3">
                        <Badge variant={share.isActive ? "default" : "outline"}>
                          {share.isRevoked
                            ? "Revoked"
                            : share.isActive
                              ? "Active"
                              : "Expired"}
                        </Badge>
                      </td>
                      <td className="px-5 py-3 text-right">
                        {!share.isRevoked && (
                          <Button
                            variant="outline"
                            size="sm"
                            disabled={revokeMutation.isPending}
                            onClick={() => revokeMutation.mutate(share.id)}
                          >
                            <Ban className="h-3.5 w-3.5" />
                            Revoke
                          </Button>
                        )}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </CardContent>
      </Card>
    </div>
  );
}
