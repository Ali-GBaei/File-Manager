import { useForm } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { useMutation } from "@tanstack/react-query";
import { Loader2 } from "lucide-react";
import { toast } from "sonner";
import { z } from "zod";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { useAuth } from "@/features/auth/AuthContext";
import { extractApiErrorMessage } from "@/lib/api";
import { accountApi } from "@/lib/features";
import { formatDate } from "@/lib/utils";

const profileSchema = z.object({
  displayName: z.string().trim().min(2, "Display name must be at least 2 characters.").max(150),
});

const passwordSchema = z
  .object({
    currentPassword: z.string().min(1, "Current password is required."),
    newPassword: z
      .string()
      .min(8, "Minimum 8 characters.")
      .regex(/[A-Z]/, "Include an uppercase letter.")
      .regex(/[a-z]/, "Include a lowercase letter.")
      .regex(/[0-9]/, "Include a number.")
      .regex(/[^a-zA-Z0-9]/, "Include a special character."),
    confirmNewPassword: z.string(),
  })
  .refine((d) => d.newPassword === d.confirmNewPassword, {
    message: "Passwords do not match.",
    path: ["confirmNewPassword"],
  });

export function SettingsPage() {
  const { user, refreshProfile } = useAuth();

  const profileForm = useForm<z.infer<typeof profileSchema>>({
    resolver: zodResolver(profileSchema),
    defaultValues: { displayName: user?.displayName ?? "" },
  });

  const passwordForm = useForm<z.infer<typeof passwordSchema>>({
    resolver: zodResolver(passwordSchema),
    defaultValues: { currentPassword: "", newPassword: "", confirmNewPassword: "" },
  });

  const profileMutation = useMutation({
    mutationFn: (displayName: string) => accountApi.updateProfile(displayName),
    onSuccess: async () => {
      await refreshProfile();
      toast.success("Profile updated.");
    },
    onError: (err) => toast.error(extractApiErrorMessage(err, "Failed to update profile.")),
  });

  const passwordMutation = useMutation({
    mutationFn: (values: z.infer<typeof passwordSchema>) => accountApi.changePassword(values),
    onSuccess: () => {
      passwordForm.reset();
      toast.success("Password changed. Other active sessions have been revoked.");
    },
    onError: (err) => toast.error(extractApiErrorMessage(err, "Failed to change password.")),
  });

  return (
    <div className="space-y-8">
      <div className="border-b border-border pb-5">
        <h1 className="text-2xl font-semibold tracking-tight">Settings</h1>
        <p className="mt-1 text-sm text-muted-foreground">
          Manage your account profile and security credentials.
        </p>
      </div>

      <div className="grid gap-6 lg:grid-cols-2">
        <Card>
          <CardHeader>
            <CardTitle className="text-base">Profile</CardTitle>
            <CardDescription>
              Joined {user ? formatDate(user.createdAtUtc) : "—"} • Role: {user?.roles.join(", ")}
            </CardDescription>
          </CardHeader>
          <CardContent>
            <form
              onSubmit={profileForm.handleSubmit((v) => profileMutation.mutate(v.displayName))}
              className="space-y-4"
            >
              <div className="space-y-1.5">
                <Label htmlFor="settings-email">Email</Label>
                <Input id="settings-email" value={user?.email ?? ""} disabled />
              </div>

              <div className="space-y-1.5">
                <Label htmlFor="settings-name">Display name</Label>
                <Input id="settings-name" {...profileForm.register("displayName")} />
                {profileForm.formState.errors.displayName && (
                  <p className="text-xs text-muted-foreground">
                    {profileForm.formState.errors.displayName.message}
                  </p>
                )}
              </div>

              <Button type="submit" disabled={profileMutation.isPending}>
                {profileMutation.isPending && <Loader2 className="h-4 w-4 animate-spin" />}
                Save changes
              </Button>
            </form>
          </CardContent>
        </Card>

        <Card>
          <CardHeader>
            <CardTitle className="text-base">Change password</CardTitle>
            <CardDescription>
              Updating your password automatically revokes refresh tokens across all other sessions.
            </CardDescription>
          </CardHeader>
          <CardContent>
            <form
              onSubmit={passwordForm.handleSubmit((v) => passwordMutation.mutate(v))}
              className="space-y-4"
            >
              <div className="space-y-1.5">
                <Label htmlFor="current-pwd">Current password</Label>
                <Input
                  id="current-pwd"
                  type="password"
                  autoComplete="current-password"
                  {...passwordForm.register("currentPassword")}
                />
                {passwordForm.formState.errors.currentPassword && (
                  <p className="text-xs text-muted-foreground">
                    {passwordForm.formState.errors.currentPassword.message}
                  </p>
                )}
              </div>

              <div className="space-y-1.5">
                <Label htmlFor="new-pwd">New password</Label>
                <Input
                  id="new-pwd"
                  type="password"
                  autoComplete="new-password"
                  {...passwordForm.register("newPassword")}
                />
                {passwordForm.formState.errors.newPassword && (
                  <p className="text-xs text-muted-foreground">
                    {passwordForm.formState.errors.newPassword.message}
                  </p>
                )}
              </div>

              <div className="space-y-1.5">
                <Label htmlFor="confirm-new-pwd">Confirm new password</Label>
                <Input
                  id="confirm-new-pwd"
                  type="password"
                  autoComplete="new-password"
                  {...passwordForm.register("confirmNewPassword")}
                />
                {passwordForm.formState.errors.confirmNewPassword && (
                  <p className="text-xs text-muted-foreground">
                    {passwordForm.formState.errors.confirmNewPassword.message}
                  </p>
                )}
              </div>

              <Button type="submit" disabled={passwordMutation.isPending}>
                {passwordMutation.isPending && <Loader2 className="h-4 w-4 animate-spin" />}
                Update password
              </Button>
            </form>
          </CardContent>
        </Card>
      </div>
    </div>
  );
}
