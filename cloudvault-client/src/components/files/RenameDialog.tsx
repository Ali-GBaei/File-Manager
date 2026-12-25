import { useEffect } from "react";
import { useForm } from "react-hook-form";
import { zodResolver } from "@hookform/resolvers/zod";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { Loader2 } from "lucide-react";
import { z } from "zod";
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
import { filesApi, foldersApi } from "@/lib/files";

const renameSchema = z.object({
  name: z
    .string()
    .trim()
    .min(1, "Name is required.")
    .max(255, "Name cannot exceed 255 characters.")
    .refine((val) => !/[\/\\<>:"|?*]/.test(val), "Name contains invalid characters."),
});

type RenameValues = z.infer<typeof renameSchema>;

interface RenameDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  target: { type: "file" | "folder"; id: string; name: string } | null;
}

export function RenameDialog({ open, onOpenChange, target }: RenameDialogProps) {
  const queryClient = useQueryClient();

  const {
    register,
    handleSubmit,
    reset,
    formState: { errors },
  } = useForm<RenameValues>({
    resolver: zodResolver(renameSchema),
    defaultValues: { name: "" },
  });

  useEffect(() => {
    if (open && target) {
      reset({ name: target.name });
    }
  }, [open, target, reset]);

  const mutation = useMutation({
    mutationFn: async (name: string): Promise<void> => {
      if (!target) throw new Error("No target selected");
      if (target.type === "file") {
        await filesApi.rename(target.id, name);
      } else {
        await foldersApi.rename(target.id, name);
      }
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ["files"] });
      void queryClient.invalidateQueries({ queryKey: ["folders"] });
      void queryClient.invalidateQueries({ queryKey: ["folder"] });
      void queryClient.invalidateQueries({ queryKey: ["dashboard"] });
      toast.success("Renamed successfully.");
      onOpenChange(false);
    },
    onError: (err) => toast.error(extractApiErrorMessage(err, "Failed to rename item.")),
  });

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="max-w-md">
        <DialogHeader>
          <DialogTitle>Rename {target?.type === "folder" ? "folder" : "file"}</DialogTitle>
          <DialogDescription>Enter a new name. Invalid characters are not allowed.</DialogDescription>
        </DialogHeader>

        <form onSubmit={handleSubmit((v) => mutation.mutate(v.name))} className="space-y-4">
          <div className="space-y-1.5">
            <Label htmlFor="rename-input">Name</Label>
            <Input id="rename-input" autoFocus {...register("name")} />
            {errors.name && <p className="text-xs text-muted-foreground">{errors.name.message}</p>}
          </div>

          <DialogFooter>
            <Button type="button" variant="outline" onClick={() => onOpenChange(false)}>
              Cancel
            </Button>
            <Button type="submit" disabled={mutation.isPending}>
              {mutation.isPending && <Loader2 className="h-4 w-4 animate-spin" />}
              Save
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  );
}
