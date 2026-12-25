import { useEffect, useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { Link, useNavigate, useParams, useSearchParams } from "react-router-dom";
import {
  ArrowDownAZ,
  ArrowUpAZ,
  ChevronLeft,
  ChevronRight,
  Copy,
  Download,
  Eye,
  FolderInput,
  FolderOpen,
  FolderPlus,
  LayoutGrid,
  List,
  MoreHorizontal,
  Pencil,
  Search,
  Share2,
  Star,
  Trash2,
  Upload,
} from "lucide-react";
import { toast } from "sonner";
import { CreateFolderDialog } from "@/components/files/CreateFolderDialog";
import { FilePreviewDialog } from "@/components/files/FilePreviewDialog";
import { FileTypeIcon, FolderIcon } from "@/components/files/FileTypeIcon";
import { MoveCopyDialog, type MoveCopyTarget } from "@/components/files/MoveCopyDialog";
import { RenameDialog } from "@/components/files/RenameDialog";
import { ShareFileDialog } from "@/components/files/ShareFileDialog";
import { UploadDialog } from "@/components/files/UploadDialog";
import { Button } from "@/components/ui/button";
import { Card } from "@/components/ui/card";
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuSeparator,
  DropdownMenuTrigger,
} from "@/components/ui/dropdown-menu";
import { Input } from "@/components/ui/input";
import { Skeleton } from "@/components/ui/skeleton";
import { extractApiErrorMessage } from "@/lib/api";
import { CATEGORY_LABELS, filesApi, foldersApi } from "@/lib/files";
import { cn, formatBytes, formatDate } from "@/lib/utils";
import { FileCategoryMap, type FileCategory, type FileItemDto, type FolderDto } from "@/types/api";

type ViewMode = "grid" | "list";
type SortField = "name" | "size" | "createdAt" | "updatedAt";

const VIEW_MODE_KEY = "cloudvault_view_mode";

function getInitialViewMode(): ViewMode {
  try {
    const saved = window.localStorage.getItem(VIEW_MODE_KEY);
    return saved === "list" ? "list" : "grid";
  } catch {
    return "grid";
  }
}

export function FileExplorerPage() {
  const { folderId } = useParams<{ folderId: string }>();
  const [searchParams, setSearchParams] = useSearchParams();
  const navigate = useNavigate();
  const queryClient = useQueryClient();

  const urlSearch = searchParams.get("search") ?? "";
  const urlAction = searchParams.get("action");

  const [viewMode, setViewMode] = useState<ViewMode>(getInitialViewMode);
  const [searchInput, setSearchInput] = useState(urlSearch);
  const [category, setCategory] = useState<FileCategory | null>(null);
  const [sortBy, setSortBy] = useState<SortField>("createdAt");
  const [sortDescending, setSortDescending] = useState(true);
  const [page, setPage] = useState(1);

  const [newFolderOpen, setNewFolderOpen] = useState(false);
  const [uploadOpen, setUploadOpen] = useState(false);
  const [previewFile, setPreviewFile] = useState<FileItemDto | null>(null);
  const [shareFile, setShareFile] = useState<FileItemDto | null>(null);
  const [moveCopyTarget, setMoveCopyTarget] = useState<MoveCopyTarget | null>(null);
  const [renameTarget, setRenameTarget] = useState<{
    type: "file" | "folder";
    id: string;
    name: string;
  } | null>(null);

  useEffect(() => {
    setSearchInput(urlSearch);
    setPage(1);
  }, [urlSearch, folderId]);

  useEffect(() => {
    if (urlAction === "upload") {
      setUploadOpen(true);
      const next = new URLSearchParams(searchParams);
      next.delete("action");
      setSearchParams(next, { replace: true });
    }
  }, [urlAction, searchParams, setSearchParams]);

  useEffect(() => {
    try {
      window.localStorage.setItem(VIEW_MODE_KEY, viewMode);
    } catch {
      // Ignore storage failures
    }
  }, [viewMode]);

  const activeFolderId = folderId ?? null;
  const isFiltering = Boolean(urlSearch.trim()) || category !== null;

  const folderDetailsQuery = useQuery({
    queryKey: ["folder", activeFolderId],
    queryFn: () => foldersApi.getById(activeFolderId!),
    enabled: activeFolderId !== null,
  });

  const rootFoldersQuery = useQuery({
    queryKey: ["folders", "root", urlSearch],
    queryFn: () =>
      foldersApi.list({
        parentFolderId: null,
        search: urlSearch.trim() || undefined,
      }),
    enabled: activeFolderId === null && category === null,
  });

  const filesQuery = useQuery({
    queryKey: ["files", activeFolderId, urlSearch, category, sortBy, sortDescending, page],
    queryFn: () =>
      filesApi.list({
        folderId: activeFolderId,
        search: urlSearch.trim() || undefined,
        category,
        sortBy,
        sortDescending,
        page,
        pageSize: 24,
      }),
  });

  const invalidateAll = () => {
    void queryClient.invalidateQueries({ queryKey: ["files"] });
    void queryClient.invalidateQueries({ queryKey: ["folders"] });
    void queryClient.invalidateQueries({ queryKey: ["folder"] });
    void queryClient.invalidateQueries({ queryKey: ["dashboard"] });
  };

  const starFileMutation = useMutation({
    mutationFn: ({ id, isStarred }: { id: string; isStarred: boolean }) =>
      filesApi.setStarred(id, isStarred),
    onSuccess: () => {
      invalidateAll();
      toast.success("Updated starred status.");
    },
    onError: (err) => toast.error(extractApiErrorMessage(err)),
  });

  const starFolderMutation = useMutation({
    mutationFn: ({ id, isStarred }: { id: string; isStarred: boolean }) =>
      foldersApi.setStarred(id, isStarred),
    onSuccess: () => {
      invalidateAll();
      toast.success("Updated starred status.");
    },
    onError: (err) => toast.error(extractApiErrorMessage(err)),
  });

  const deleteFileMutation = useMutation({
    mutationFn: (id: string) => filesApi.delete(id),
    onSuccess: () => {
      invalidateAll();
      toast.success("File moved to trash.");
    },
    onError: (err) => toast.error(extractApiErrorMessage(err)),
  });

  const deleteFolderMutation = useMutation({
    mutationFn: (id: string) => foldersApi.delete(id),
    onSuccess: () => {
      invalidateAll();
      toast.success("Folder moved to trash.");
    },
    onError: (err) => toast.error(extractApiErrorMessage(err)),
  });

  const handleDownload = async (file: FileItemDto) => {
    try {
      await filesApi.triggerDownload(file.id, file.originalName);
    } catch (err) {
      toast.error(extractApiErrorMessage(err, "Download failed."));
    }
  };

  const folders: FolderDto[] =
    category !== null
      ? []
      : activeFolderId !== null
        ? (folderDetailsQuery.data?.subFolders ?? [])
        : (rootFoldersQuery.data ?? []);

  const files: FileItemDto[] = filesQuery.data?.items ?? [];
  const breadcrumbs = activeFolderId ? (folderDetailsQuery.data?.breadcrumbs ?? []) : [];
  const isLoading =
    filesQuery.isLoading ||
    (activeFolderId ? folderDetailsQuery.isLoading : rootFoldersQuery.isLoading);

  const applySearch = (value: string) => {
    const next = new URLSearchParams(searchParams);
    if (value.trim()) {
      next.set("search", value.trim());
    } else {
      next.delete("search");
    }
    setSearchParams(next);
  };

  const renderFolderMenu = (folder: FolderDto) => (
    <DropdownMenu>
      <DropdownMenuTrigger asChild>
        <Button variant="ghost" size="icon-sm" aria-label="Folder actions">
          <MoreHorizontal className="h-4 w-4" />
        </Button>
      </DropdownMenuTrigger>
      <DropdownMenuContent align="end">
        <DropdownMenuItem onSelect={() => navigate(`/files/${folder.id}`)}>
          <FolderOpen className="h-4 w-4" />
          Open
        </DropdownMenuItem>
        <DropdownMenuItem
          onSelect={() => starFolderMutation.mutate({ id: folder.id, isStarred: !folder.isStarred })}
        >
          <Star className="h-4 w-4" />
          {folder.isStarred ? "Unstar" : "Star"}
        </DropdownMenuItem>
        <DropdownMenuItem
          onSelect={() => setRenameTarget({ type: "folder", id: folder.id, name: folder.name })}
        >
          <Pencil className="h-4 w-4" />
          Rename
        </DropdownMenuItem>
        <DropdownMenuItem
          onSelect={() =>
            setMoveCopyTarget({ mode: "move", entityType: "folder", id: folder.id, name: folder.name })
          }
        >
          <FolderInput className="h-4 w-4" />
          Move
        </DropdownMenuItem>
        <DropdownMenuSeparator />
        <DropdownMenuItem onSelect={() => deleteFolderMutation.mutate(folder.id)}>
          <Trash2 className="h-4 w-4" />
          Move to trash
        </DropdownMenuItem>
      </DropdownMenuContent>
    </DropdownMenu>
  );

  const renderFileMenu = (file: FileItemDto) => (
    <DropdownMenu>
      <DropdownMenuTrigger asChild>
        <Button variant="ghost" size="icon-sm" aria-label="File actions">
          <MoreHorizontal className="h-4 w-4" />
        </Button>
      </DropdownMenuTrigger>
      <DropdownMenuContent align="end">
        <DropdownMenuItem onSelect={() => setPreviewFile(file)}>
          <Eye className="h-4 w-4" />
          Preview &amp; Details
        </DropdownMenuItem>
        <DropdownMenuItem onSelect={() => void handleDownload(file)}>
          <Download className="h-4 w-4" />
          Download
        </DropdownMenuItem>
        <DropdownMenuItem onSelect={() => setShareFile(file)}>
          <Share2 className="h-4 w-4" />
          Share
        </DropdownMenuItem>
        <DropdownMenuSeparator />
        <DropdownMenuItem
          onSelect={() => starFileMutation.mutate({ id: file.id, isStarred: !file.isStarred })}
        >
          <Star className="h-4 w-4" />
          {file.isStarred ? "Unstar" : "Star"}
        </DropdownMenuItem>
        <DropdownMenuItem
          onSelect={() => setRenameTarget({ type: "file", id: file.id, name: file.originalName })}
        >
          <Pencil className="h-4 w-4" />
          Rename
        </DropdownMenuItem>
        <DropdownMenuItem
          onSelect={() =>
            setMoveCopyTarget({ mode: "move", entityType: "file", id: file.id, name: file.originalName })
          }
        >
          <FolderInput className="h-4 w-4" />
          Move
        </DropdownMenuItem>
        <DropdownMenuItem
          onSelect={() =>
            setMoveCopyTarget({ mode: "copy", entityType: "file", id: file.id, name: file.originalName })
          }
        >
          <Copy className="h-4 w-4" />
          Copy
        </DropdownMenuItem>
        <DropdownMenuSeparator />
        <DropdownMenuItem onSelect={() => deleteFileMutation.mutate(file.id)}>
          <Trash2 className="h-4 w-4" />
          Move to trash
        </DropdownMenuItem>
      </DropdownMenuContent>
    </DropdownMenu>
  );

  return (
    <div className="space-y-6">
      {/* Header & Breadcrumbs */}
      <div className="flex flex-col justify-between gap-4 border-b border-border pb-5 sm:flex-row sm:items-end">
        <div className="min-w-0 space-y-1.5">
          <nav aria-label="Breadcrumb" className="flex flex-wrap items-center gap-1.5 text-sm">
            <Link
              to="/files"
              className={cn(
                "transition-colors hover:text-foreground",
                !activeFolderId ? "font-semibold text-foreground" : "text-muted-foreground",
              )}
            >
              My Files
            </Link>
            {breadcrumbs.map((crumb, idx) => (
              <span key={crumb.id} className="inline-flex items-center gap-1.5">
                <ChevronRight className="h-3.5 w-3.5 text-muted-foreground" />
                <Link
                  to={`/files/${crumb.id}`}
                  className={cn(
                    "max-w-[180px] truncate transition-colors hover:text-foreground",
                    idx === breadcrumbs.length - 1
                      ? "font-semibold text-foreground"
                      : "text-muted-foreground",
                  )}
                >
                  {crumb.name}
                </Link>
              </span>
            ))}
          </nav>
          <p className="text-xs text-muted-foreground">
            {isFiltering
              ? "Showing filtered results across your workspace."
              : "Organize folders and files in your private vault."}
          </p>
        </div>

        <div className="flex items-center gap-2">
          <Button variant="outline" size="sm" onClick={() => setNewFolderOpen(true)}>
            <FolderPlus className="h-3.5 w-3.5" />
            <span>New folder</span>
          </Button>
          <Button size="sm" onClick={() => setUploadOpen(true)}>
            <Upload className="h-3.5 w-3.5" />
            <span>Upload</span>
          </Button>
        </div>
      </div>

      {/* Toolbar */}
      <div className="flex flex-col gap-3 lg:flex-row lg:items-center lg:justify-between">
        <div className="flex flex-wrap items-center gap-2">
          <form
            onSubmit={(e) => {
              e.preventDefault();
              applySearch(searchInput);
            }}
            className="relative w-full sm:w-64"
          >
            <Search className="pointer-events-none absolute left-2.5 top-1/2 h-3.5 w-3.5 -translate-y-1/2 text-muted-foreground" />
            <Input
              value={searchInput}
              onChange={(e) => setSearchInput(e.target.value)}
              placeholder="Filter by name..."
              className="h-8 pl-8 text-xs"
            />
          </form>

          <select
            aria-label="Filter by category"
            value={category ?? ""}
            onChange={(e) => {
              setCategory(e.target.value ? (Number(e.target.value) as FileCategory) : null);
              setPage(1);
            }}
            className="h-8 rounded-md border border-input bg-background px-2.5 text-xs focus-visible:outline-none focus-visible:ring-1 focus-visible:ring-ring"
          >
            <option value="">All types</option>
            {Object.values(FileCategoryMap).map((cat) => (
              <option key={cat} value={cat}>
                {CATEGORY_LABELS[cat]}
              </option>
            ))}
          </select>
        </div>

        <div className="flex items-center gap-2">
          <select
            aria-label="Sort by"
            value={sortBy}
            onChange={(e) => {
              setSortBy(e.target.value as SortField);
              setPage(1);
            }}
            className="h-8 rounded-md border border-input bg-background px-2.5 text-xs focus-visible:outline-none focus-visible:ring-1 focus-visible:ring-ring"
          >
            <option value="createdAt">Date added</option>
            <option value="updatedAt">Last modified</option>
            <option value="name">Name</option>
            <option value="size">Size</option>
          </select>

          <Button
            variant="outline"
            size="icon-sm"
            onClick={() => setSortDescending((prev) => !prev)}
            aria-label="Toggle sort order"
            title={sortDescending ? "Descending" : "Ascending"}
          >
            {sortDescending ? (
              <ArrowDownAZ className="h-3.5 w-3.5" />
            ) : (
              <ArrowUpAZ className="h-3.5 w-3.5" />
            )}
          </Button>

          <div className="inline-flex rounded-md border border-border p-0.5">
            <button
              type="button"
              onClick={() => setViewMode("grid")}
              className={cn(
                "rounded-sm p-1.5 transition-colors cursor-pointer",
                viewMode === "grid"
                  ? "bg-primary text-primary-foreground"
                  : "text-muted-foreground hover:text-foreground",
              )}
              aria-label="Grid view"
            >
              <LayoutGrid className="h-3.5 w-3.5" />
            </button>
            <button
              type="button"
              onClick={() => setViewMode("list")}
              className={cn(
                "rounded-sm p-1.5 transition-colors cursor-pointer",
                viewMode === "list"
                  ? "bg-primary text-primary-foreground"
                  : "text-muted-foreground hover:text-foreground",
              )}
              aria-label="List view"
            >
              <List className="h-3.5 w-3.5" />
            </button>
          </div>
        </div>
      </div>

      {/* Content */}
      {isLoading ? (
        <div className="grid gap-3 sm:grid-cols-2 md:grid-cols-3 lg:grid-cols-4">
          {Array.from({ length: 8 }).map((_, i) => (
            <Skeleton key={i} className="h-28 w-full rounded-lg" />
          ))}
        </div>
      ) : folders.length === 0 && files.length === 0 ? (
        <Card className="border-dashed py-16 text-center">
          <div className="mx-auto flex max-w-sm flex-col items-center gap-2 px-4">
            <FolderOpen className="h-8 w-8 text-muted-foreground" />
            <p className="text-sm font-medium">
              {isFiltering ? "No matching items found" : "This folder is empty"}
            </p>
            <p className="text-xs text-muted-foreground">
              {isFiltering
                ? "Try clearing your search or category filter."
                : "Upload files or create a folder to organize your vault."}
            </p>
            {isFiltering ? (
              <Button
                variant="outline"
                size="sm"
                className="mt-2"
                onClick={() => {
                  setCategory(null);
                  setSearchInput("");
                  applySearch("");
                }}
              >
                Clear filters
              </Button>
            ) : (
              <div className="mt-2 flex items-center gap-2">
                <Button variant="outline" size="sm" onClick={() => setNewFolderOpen(true)}>
                  New folder
                </Button>
                <Button size="sm" onClick={() => setUploadOpen(true)}>
                  Upload files
                </Button>
              </div>
            )}
          </div>
        </Card>
      ) : viewMode === "grid" ? (
        <div className="space-y-6">
          {folders.length > 0 && (
            <section className="space-y-2.5">
              <h2 className="text-xs font-medium uppercase tracking-wider text-muted-foreground">
                Folders ({folders.length})
              </h2>
              <div className="grid gap-3 sm:grid-cols-2 md:grid-cols-3 lg:grid-cols-4">
                {folders.map((folder) => (
                  <Card
                    key={folder.id}
                    className="group flex items-center justify-between gap-2 p-3.5 transition-colors hover:bg-secondary/40"
                  >
                    <button
                      type="button"
                      onClick={() => navigate(`/files/${folder.id}`)}
                      className="flex min-w-0 flex-1 items-center gap-3 text-left cursor-pointer"
                    >
                      <div className="flex h-9 w-9 shrink-0 items-center justify-center rounded-md border border-border bg-secondary/50">
                        <FolderIcon className="h-4.5 w-4.5" />
                      </div>
                      <div className="min-w-0">
                        <div className="flex items-center gap-1.5">
                          <p className="truncate text-sm font-medium">{folder.name}</p>
                          {folder.isStarred && <Star className="h-3 w-3 shrink-0 fill-foreground" />}
                        </div>
                        <p className="text-xs text-muted-foreground tabular-nums">
                          {folder.subFolderCount + folder.fileCount} items
                        </p>
                      </div>
                    </button>
                    {renderFolderMenu(folder)}
                  </Card>
                ))}
              </div>
            </section>
          )}

          {files.length > 0 && (
            <section className="space-y-2.5">
              <h2 className="text-xs font-medium uppercase tracking-wider text-muted-foreground">
                Files ({filesQuery.data?.totalCount ?? files.length})
              </h2>
              <div className="grid gap-3 sm:grid-cols-2 md:grid-cols-3 lg:grid-cols-4">
                {files.map((file) => (
                  <Card
                    key={file.id}
                    className="group flex flex-col justify-between p-4 transition-colors hover:bg-secondary/40"
                  >
                    <div className="flex items-start justify-between gap-2">
                      <button
                        type="button"
                        onClick={() => setPreviewFile(file)}
                        className="flex h-10 w-10 items-center justify-center rounded-md border border-border bg-background cursor-pointer"
                        aria-label={`Preview ${file.originalName}`}
                      >
                        <FileTypeIcon category={file.category} className="h-5 w-5" />
                      </button>
                      {renderFileMenu(file)}
                    </div>

                    <button
                      type="button"
                      onClick={() => setPreviewFile(file)}
                      className="mt-4 min-w-0 text-left cursor-pointer"
                    >
                      <div className="flex items-center gap-1.5">
                        <p className="truncate text-sm font-medium" title={file.originalName}>
                          {file.originalName}
                        </p>
                        {file.isStarred && <Star className="h-3 w-3 shrink-0 fill-foreground" />}
                      </div>
                      <div className="mt-1 flex items-center justify-between text-xs text-muted-foreground tabular-nums">
                        <span>{formatBytes(file.sizeBytes)}</span>
                        <span>{formatDate(file.updatedAtUtc)}</span>
                      </div>
                    </button>
                  </Card>
                ))}
              </div>
            </section>
          )}
        </div>
      ) : (
        <Card className="overflow-hidden">
          <div className="overflow-x-auto">
            <table className="w-full text-left text-sm">
              <thead className="border-b border-border bg-secondary/40 text-xs uppercase tracking-wider text-muted-foreground">
                <tr>
                  <th className="px-4 py-2.5 font-medium">Name</th>
                  <th className="hidden px-4 py-2.5 font-medium sm:table-cell">Type</th>
                  <th className="px-4 py-2.5 text-right font-medium">Size</th>
                  <th className="hidden px-4 py-2.5 text-right font-medium md:table-cell">Modified</th>
                  <th className="w-12 px-3 py-2.5" />
                </tr>
              </thead>
              <tbody className="divide-y divide-border">
                {folders.map((folder) => (
                  <tr key={folder.id} className="transition-colors hover:bg-secondary/40">
                    <td className="px-4 py-2.5">
                      <button
                        type="button"
                        onClick={() => navigate(`/files/${folder.id}`)}
                        className="flex items-center gap-2.5 font-medium cursor-pointer"
                      >
                        <FolderIcon />
                        <span className="truncate max-w-[260px]">{folder.name}</span>
                        {folder.isStarred && <Star className="h-3 w-3 fill-foreground" />}
                      </button>
                    </td>
                    <td className="hidden px-4 py-2.5 text-xs text-muted-foreground sm:table-cell">
                      Folder
                    </td>
                    <td className="px-4 py-2.5 text-right text-xs text-muted-foreground tabular-nums">
                      {folder.subFolderCount + folder.fileCount} items
                    </td>
                    <td className="hidden px-4 py-2.5 text-right text-xs text-muted-foreground tabular-nums md:table-cell">
                      {formatDate(folder.updatedAtUtc)}
                    </td>
                    <td className="px-3 py-2 text-right">{renderFolderMenu(folder)}</td>
                  </tr>
                ))}

                {files.map((file) => (
                  <tr key={file.id} className="transition-colors hover:bg-secondary/40">
                    <td className="px-4 py-2.5">
                      <button
                        type="button"
                        onClick={() => setPreviewFile(file)}
                        className="flex items-center gap-2.5 font-medium text-left cursor-pointer"
                      >
                        <FileTypeIcon category={file.category} />
                        <span className="truncate max-w-[260px]" title={file.originalName}>
                          {file.originalName}
                        </span>
                        {file.isStarred && <Star className="h-3 w-3 fill-foreground" />}
                      </button>
                    </td>
                    <td className="hidden px-4 py-2.5 text-xs text-muted-foreground sm:table-cell">
                      {CATEGORY_LABELS[file.category]}
                    </td>
                    <td className="px-4 py-2.5 text-right text-xs text-muted-foreground tabular-nums">
                      {formatBytes(file.sizeBytes)}
                    </td>
                    <td className="hidden px-4 py-2.5 text-right text-xs text-muted-foreground tabular-nums md:table-cell">
                      {formatDate(file.updatedAtUtc)}
                    </td>
                    <td className="px-3 py-2 text-right">{renderFileMenu(file)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </Card>
      )}

      {/* Pagination */}
      {filesQuery.data && filesQuery.data.totalPages > 1 && (
        <div className="flex items-center justify-between border-t border-border pt-4 text-xs text-muted-foreground">
          <span className="tabular-nums">
            Page {filesQuery.data.page} of {filesQuery.data.totalPages} ({filesQuery.data.totalCount}{" "}
            files)
          </span>
          <div className="flex items-center gap-2">
            <Button
              variant="outline"
              size="sm"
              disabled={!filesQuery.data.hasPreviousPage}
              onClick={() => setPage((p) => Math.max(1, p - 1))}
            >
              <ChevronLeft className="h-3.5 w-3.5" />
              Previous
            </Button>
            <Button
              variant="outline"
              size="sm"
              disabled={!filesQuery.data.hasNextPage}
              onClick={() => setPage((p) => p + 1)}
            >
              Next
              <ChevronRight className="h-3.5 w-3.5" />
            </Button>
          </div>
        </div>
      )}

      <CreateFolderDialog
        open={newFolderOpen}
        onOpenChange={setNewFolderOpen}
        parentFolderId={activeFolderId}
      />
      <UploadDialog open={uploadOpen} onOpenChange={setUploadOpen} folderId={activeFolderId} />
      <FilePreviewDialog
        open={previewFile !== null}
        onOpenChange={(o) => !o && setPreviewFile(null)}
        file={previewFile}
      />
      <ShareFileDialog
        open={shareFile !== null}
        onOpenChange={(o) => !o && setShareFile(null)}
        file={shareFile}
      />
      <MoveCopyDialog
        open={moveCopyTarget !== null}
        onOpenChange={(o) => !o && setMoveCopyTarget(null)}
        target={moveCopyTarget}
      />
      <RenameDialog
        open={renameTarget !== null}
        onOpenChange={(open) => {
          if (!open) setRenameTarget(null);
        }}
        target={renameTarget}
      />
    </div>
  );
}
