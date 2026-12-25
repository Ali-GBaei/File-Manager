import { api } from "@/lib/api";
import {
  FileCategoryMap,
  type DashboardSummaryDto,
  type FileCategory,
  type FileItemDto,
  type FolderDetailsDto,
  type FolderDto,
  type PagedResult,
  type StorageUsageDto,
} from "@/types/api";

export const CATEGORY_LABELS: Record<FileCategory, string> = {
  [FileCategoryMap.Document]: "Documents",
  [FileCategoryMap.Image]: "Images",
  [FileCategoryMap.Video]: "Videos",
  [FileCategoryMap.Audio]: "Audio",
  [FileCategoryMap.Pdf]: "PDF",
  [FileCategoryMap.Archive]: "Archives",
  [FileCategoryMap.Other]: "Other",
};

export interface FileQueryParams {
  folderId?: string | null;
  search?: string;
  category?: FileCategory | null;
  starredOnly?: boolean;
  recentOnly?: boolean;
  sortBy?: "name" | "size" | "createdAt" | "updatedAt";
  sortDescending?: boolean;
  page?: number;
  pageSize?: number;
}

export const dashboardApi = {
  getSummary: async () => {
    const { data } = await api.get<DashboardSummaryDto>("/dashboard/summary");
    return data;
  },
  getStorageUsage: async () => {
    const { data } = await api.get<StorageUsageDto>("/dashboard/storage-usage");
    return data;
  },
};

export const foldersApi = {
  list: async (params?: { parentFolderId?: string | null; starredOnly?: boolean; search?: string }) => {
    const { data } = await api.get<FolderDto[]>("/folders", {
      params: {
        parentFolderId: params?.parentFolderId ?? undefined,
        starredOnly: params?.starredOnly ? true : undefined,
        search: params?.search?.trim() || undefined,
      },
    });
    return data;
  },
  getById: async (id: string) => {
    const { data } = await api.get<FolderDetailsDto>(`/folders/${id}`);
    return data;
  },
  create: async (payload: { name: string; parentFolderId?: string | null }) => {
    const { data } = await api.post<FolderDto>("/folders", payload);
    return data;
  },
  rename: async (id: string, name: string) => {
    const { data } = await api.put<FolderDto>(`/folders/${id}`, { name });
    return data;
  },
  move: async (id: string, targetParentFolderId: string | null) => {
    const { data } = await api.post<FolderDto>(`/folders/${id}/move`, { targetParentFolderId });
    return data;
  },
  setStarred: async (id: string, isStarred: boolean) => {
    const { data } = await api.put<FolderDto>(`/folders/${id}/star`, { isStarred });
    return data;
  },
  delete: async (id: string) => {
    await api.delete(`/folders/${id}`);
  },
};

export const filesApi = {
  list: async (params: FileQueryParams) => {
    const { data } = await api.get<PagedResult<FileItemDto>>("/files", {
      params: {
        folderId: params.folderId ?? undefined,
        search: params.search?.trim() || undefined,
        category: params.category ?? undefined,
        starredOnly: params.starredOnly ? true : undefined,
        recentOnly: params.recentOnly ? true : undefined,
        sortBy: params.sortBy ?? "createdAt",
        sortDescending: params.sortDescending ?? true,
        page: params.page ?? 1,
        pageSize: params.pageSize ?? 24,
      },
    });
    return data;
  },
  getById: async (id: string) => {
    const { data } = await api.get<FileItemDto>(`/files/${id}`);
    return data;
  },
  rename: async (id: string, name: string) => {
    const { data } = await api.put<FileItemDto>(`/files/${id}/rename`, { name });
    return data;
  },
  move: async (id: string, targetFolderId: string | null) => {
    const { data } = await api.post<FileItemDto>(`/files/${id}/move`, { targetFolderId });
    return data;
  },
  copy: async (id: string, targetFolderId: string | null, newName?: string) => {
    const { data } = await api.post<FileItemDto>(`/files/${id}/copy`, { targetFolderId, newName });
    return data;
  },
  setStarred: async (id: string, isStarred: boolean) => {
    const { data } = await api.put<FileItemDto>(`/files/${id}/star`, { isStarred });
    return data;
  },
  delete: async (id: string) => {
    await api.delete(`/files/${id}`);
  },
  upload: async (
    file: File,
    folderId: string | null,
    onProgress?: (percent: number) => void,
    signal?: AbortSignal,
  ) => {
    const formData = new FormData();
    formData.append("file", file);

    const { data } = await api.post<FileItemDto>("/files/upload", formData, {
      params: { folderId: folderId ?? undefined },
      headers: { "Content-Type": "multipart/form-data" },
      signal,
      onUploadProgress: (event) => {
        if (!onProgress) return;
        const total = event.total ?? file.size;
        if (total > 0) {
          onProgress(Math.min(100, Math.round((event.loaded / total) * 100)));
        }
      },
    });
    return data;
  },
  downloadBlob: async (id: string, inline = false, signal?: AbortSignal) => {
    const response = await api.get<Blob>(`/files/${id}/download`, {
      params: { inline },
      responseType: "blob",
      signal,
    });
    return response.data;
  },
  triggerDownload: async (id: string, fileName: string) => {
    const blob = await filesApi.downloadBlob(id, false);
    const url = URL.createObjectURL(blob);
    const link = document.createElement("a");
    link.href = url;
    link.download = fileName;
    document.body.appendChild(link);
    link.click();
    link.remove();
    window.setTimeout(() => URL.revokeObjectURL(url), 1000);
  },
};
