import axios from "axios";
import { api } from "@/lib/api";
import { env } from "@/lib/env";
import type {
  CreateShareResponse,
  FileCategory,
  ShareDto,
  SharePermission,
  TrashItemDto,
  UserProfile,
} from "@/types/api";

export interface PublicShareInfoDto {
  fileName: string;
  extension: string;
  contentType: string;
  category: FileCategory;
  sizeBytes: number;
  permission: SharePermission;
  requiresPassword: boolean;
  expiresAtUtc: string | null;
}

export const trashApi = {
  list: async () => {
    const { data } = await api.get<TrashItemDto[]>("/trash");
    return data;
  },
  restore: async (id: string) => {
    const { data } = await api.post<{ restoredFolders: number; restoredFiles: number }>(
      `/trash/${id}/restore`,
    );
    return data;
  },
  permanentlyDelete: async (id: string) => {
    const { data } = await api.delete<{
      deletedFolders: number;
      deletedFiles: number;
      reclaimedBytes: number;
    }>(`/trash/${id}`);
    return data;
  },
  empty: async () => {
    const { data } = await api.delete<{
      deletedFolders: number;
      deletedFiles: number;
      reclaimedBytes: number;
    }>("/trash");
    return data;
  },
};

export const sharesApi = {
  list: async () => {
    const { data } = await api.get<ShareDto[]>("/shares");
    return data;
  },
  create: async (payload: {
    fileItemId: string;
    permission: SharePermission;
    password?: string | null;
    expiresAtUtc?: string | null;
    maxAccessCount?: number | null;
  }) => {
    const { data } = await api.post<CreateShareResponse>("/shares", payload);
    return data;
  },
  revoke: async (id: string) => {
    await api.delete(`/shares/${id}`);
  },
  getPublicInfo: async (token: string) => {
    const { data } = await axios.get<PublicShareInfoDto>(
      `${env.apiBaseUrl}/public/shares/${encodeURIComponent(token)}`,
    );
    return data;
  },
  accessPublicBlob: async (token: string, password: string | null, download: boolean) => {
    const { data } = await axios.post<Blob>(
      `${env.apiBaseUrl}/public/shares/${encodeURIComponent(token)}/access`,
      { password: password || null },
      {
        params: { download },
        responseType: "blob",
      },
    );
    return data;
  },
};

export const accountApi = {
  updateProfile: async (displayName: string) => {
    const { data } = await api.put<UserProfile>("/auth/me", { displayName });
    return data;
  },
  changePassword: async (payload: {
    currentPassword: string;
    newPassword: string;
    confirmNewPassword: string;
  }) => {
    await api.post("/auth/change-password", payload);
  },
};
