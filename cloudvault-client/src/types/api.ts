export type FileCategory = 1 | 2 | 3 | 4 | 5 | 6 | 7;
export const FileCategoryMap = {
  Document: 1,
  Image: 2,
  Video: 3,
  Audio: 4,
  Pdf: 5,
  Archive: 6,
  Other: 7,
} as const;

export type SharePermission = 1 | 2;
export const SharePermissionMap = {
  ReadOnly: 1,
  ReadAndDownload: 2,
} as const;

export type TargetEntityType = 1 | 2;
export const TargetEntityTypeMap = {
  File: 1,
  Folder: 2,
} as const;

export interface ProblemDetails {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
  code?: string;
  traceId?: string;
  errors?: Record<string, string[]>;
}

export interface UserProfile {
  id: string;
  email: string;
  displayName: string;
  avatarUrl: string | null;
  roles: string[];
  createdAtUtc: string;
}

export interface AuthResponse {
  accessToken: string;
  accessTokenExpiresAtUtc: string;
  refreshToken: string;
  refreshTokenExpiresAtUtc: string;
  user: UserProfile;
}

export interface FileItemDto {
  id: string;
  originalName: string;
  extension: string;
  contentType: string;
  category: FileCategory;
  sizeBytes: number;
  checksum: string;
  folderId: string | null;
  isStarred: boolean;
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
  hasPreviousPage: boolean;
  hasNextPage: boolean;
}

export interface FolderDto {
  id: string;
  name: string;
  parentFolderId: string | null;
  isStarred: boolean;
  createdAtUtc: string;
  updatedAtUtc: string;
  subFolderCount: number;
  fileCount: number;
}

export interface BreadcrumbItemDto {
  id: string;
  name: string;
}

export interface FolderDetailsDto {
  id: string;
  name: string;
  parentFolderId: string | null;
  isStarred: boolean;
  createdAtUtc: string;
  updatedAtUtc: string;
  breadcrumbs: BreadcrumbItemDto[];
  subFolders: FolderDto[];
  files: FileItemDto[];
}

export interface BatchUploadResult {
  uploaded: FileItemDto[];
  failed: { fileName: string; code: string; message: string }[];
}

export interface TrashItemDto {
  id: string;
  itemType: TargetEntityType;
  name: string;
  sizeBytes: number | null;
  category: FileCategory | null;
  contentType: string | null;
  deletedAtUtc: string;
  expiresAtUtc: string;
  deletedBatchId: string | null;
}

export interface ShareDto {
  id: string;
  fileItemId: string;
  fileName: string;
  tokenPrefix: string;
  permission: SharePermission;
  requiresPassword: boolean;
  expiresAtUtc: string | null;
  maxAccessCount: number | null;
  accessCount: number;
  isRevoked: boolean;
  revokedAtUtc: string | null;
  isActive: boolean;
  createdAtUtc: string;
}

export interface CreateShareResponse {
  share: ShareDto;
  shareToken: string;
}

export interface CategoryUsageDto {
  category: FileCategory;
  fileCount: number;
  totalBytes: number;
}

export interface DashboardSummaryDto {
  usedBytes: number;
  quotaBytes: number;
  availableBytes: number;
  usagePercentage: number;
  totalFiles: number;
  totalFolders: number;
  starredCount: number;
  activeSharesCount: number;
  trashCount: number;
  recentFiles: FileItemDto[];
  categoryBreakdown: CategoryUsageDto[];
}

export interface StorageUsageDto {
  usedBytes: number;
  quotaBytes: number;
  availableBytes: number;
  usagePercentage: number;
  trashBytes: number;
  totalFiles: number;
  totalFolders: number;
  byCategory: CategoryUsageDto[];
}
