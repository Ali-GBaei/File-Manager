import {
  File,
  FileArchive,
  FileAudio,
  FileImage,
  FileText,
  FileVideo,
  Folder,
} from "lucide-react";
import { FileCategoryMap, type FileCategory } from "@/types/api";
import { cn } from "@/lib/utils";

interface FileTypeIconProps {
  category: FileCategory;
  className?: string;
}

export function FileTypeIcon({ category, className }: FileTypeIconProps) {
  const iconClass = cn("h-4 w-4 shrink-0 text-foreground", className);

  switch (category) {
    case FileCategoryMap.Image:
      return <FileImage className={iconClass} />;
    case FileCategoryMap.Video:
      return <FileVideo className={iconClass} />;
    case FileCategoryMap.Audio:
      return <FileAudio className={iconClass} />;
    case FileCategoryMap.Pdf:
      return <FileText className={iconClass} />;
    case FileCategoryMap.Document:
      return <FileText className={iconClass} />;
    case FileCategoryMap.Archive:
      return <FileArchive className={iconClass} />;
    default:
      return <File className={iconClass} />;
  }
}

export function FolderIcon({ className }: { className?: string }) {
  return <Folder className={cn("h-4 w-4 shrink-0 text-foreground fill-foreground/10", className)} />;
}
