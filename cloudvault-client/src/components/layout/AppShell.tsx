import { useState, type FormEvent, type ReactNode } from "react";
import { NavLink, useNavigate } from "react-router-dom";
import * as DialogPrimitive from "@radix-ui/react-dialog";
import {
  Bell,
  Clock,
  FolderOpen,
  HardDrive,
  LayoutDashboard,
  LogOut,
  Menu,
  Moon,
  Search,
  Settings,
  Share2,
  Star,
  Sun,
  Trash2,
  Upload,
  User,
  X,
} from "lucide-react";
import { BrandLogo } from "@/components/common/BrandLogo";
import { Avatar, AvatarFallback } from "@/components/ui/avatar";
import { Button } from "@/components/ui/button";
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuLabel,
  DropdownMenuSeparator,
  DropdownMenuTrigger,
} from "@/components/ui/dropdown-menu";
import { Input } from "@/components/ui/input";
import { Separator } from "@/components/ui/separator";
import { useAuth } from "@/features/auth/AuthContext";
import { useTheme } from "@/features/theme/ThemeProvider";
import { cn, getInitials } from "@/lib/utils";
import { toast } from "sonner";

const primaryNav = [
  { label: "Overview", to: "/", icon: LayoutDashboard, end: true },
  { label: "My Files", to: "/files", icon: FolderOpen },
  { label: "Recent", to: "/recent", icon: Clock },
  { label: "Starred", to: "/starred", icon: Star },
  { label: "Shared", to: "/shared", icon: Share2 },
  { label: "Trash", to: "/trash", icon: Trash2 },
];

const secondaryNav = [
  { label: "Storage", to: "/storage", icon: HardDrive },
  { label: "Settings", to: "/settings", icon: Settings },
];

interface AppShellProps {
  children: ReactNode;
  onUploadClick?: () => void;
}

export function AppShell({ children, onUploadClick }: AppShellProps) {
  const { user, logout } = useAuth();
  const { theme, toggleTheme } = useTheme();
  const navigate = useNavigate();
  const [mobileOpen, setMobileOpen] = useState(false);
  const [searchValue, setSearchValue] = useState("");

  const handleSearch = (e: FormEvent) => {
    e.preventDefault();
    const trimmed = searchValue.trim();
    if (trimmed) {
      navigate(`/files?search=${encodeURIComponent(trimmed)}`);
    } else {
      navigate("/files");
    }
  };

  const handleUpload = () => {
    if (onUploadClick) {
      onUploadClick();
    } else {
      navigate("/files?action=upload");
    }
  };

  const handleLogout = async () => {
    await logout();
    navigate("/login", { replace: true });
    toast.success("Signed out successfully.");
  };

  const renderNavItems = (onNavigate?: () => void) => (
    <div className="flex flex-1 flex-col justify-between gap-6 py-4">
      <nav className="space-y-1 px-3" aria-label="Main navigation">
        {primaryNav.map((item) => (
          <NavLink
            key={item.to}
            to={item.to}
            end={item.end}
            onClick={onNavigate}
            className={({ isActive }) =>
              cn(
                "flex items-center gap-2.5 rounded-md px-2.5 py-2 text-sm font-medium transition-colors",
                isActive
                  ? "bg-primary text-primary-foreground"
                  : "text-muted-foreground hover:bg-sidebar-accent hover:text-foreground",
              )
            }
          >
            <item.icon className="h-4 w-4 shrink-0" />
            <span>{item.label}</span>
          </NavLink>
        ))}
      </nav>

      <div className="space-y-1 px-3">
        <Separator className="mb-3" />
        {secondaryNav.map((item) => (
          <NavLink
            key={item.to}
            to={item.to}
            onClick={onNavigate}
            className={({ isActive }) =>
              cn(
                "flex items-center gap-2.5 rounded-md px-2.5 py-2 text-sm font-medium transition-colors",
                isActive
                  ? "bg-primary text-primary-foreground"
                  : "text-muted-foreground hover:bg-sidebar-accent hover:text-foreground",
              )
            }
          >
            <item.icon className="h-4 w-4 shrink-0" />
            <span>{item.label}</span>
          </NavLink>
        ))}
      </div>
    </div>
  );

  return (
    <div className="flex h-full min-h-screen bg-background text-foreground">
      {/* Desktop Sidebar */}
      <aside className="hidden w-60 shrink-0 flex-col border-r border-sidebar-border bg-sidebar lg:flex">
        <div className="flex h-14 items-center border-b border-sidebar-border px-5">
          <BrandLogo />
        </div>
        {renderNavItems()}
      </aside>

      {/* Mobile Drawer */}
      <DialogPrimitive.Root open={mobileOpen} onOpenChange={setMobileOpen}>
        <DialogPrimitive.Portal>
          <DialogPrimitive.Overlay className="fixed inset-0 z-50 bg-black/50 backdrop-blur-[1px] lg:hidden" />
          <DialogPrimitive.Content
            className="fixed inset-y-0 left-0 z-50 flex w-64 flex-col border-r border-sidebar-border bg-sidebar shadow-xl lg:hidden"
            aria-describedby={undefined}
          >
            <DialogPrimitive.Title className="sr-only">Navigation menu</DialogPrimitive.Title>
            <div className="flex h-14 items-center justify-between border-b border-sidebar-border px-4">
              <BrandLogo />
              <DialogPrimitive.Close
                className="rounded-md p-1.5 text-muted-foreground hover:bg-accent hover:text-foreground"
                aria-label="Close navigation"
              >
                <X className="h-4 w-4" />
              </DialogPrimitive.Close>
            </div>
            {renderNavItems(() => setMobileOpen(false))}
          </DialogPrimitive.Content>
        </DialogPrimitive.Portal>
      </DialogPrimitive.Root>

      {/* Main Column */}
      <div className="flex min-w-0 flex-1 flex-col">
        {/* Top Bar */}
        <header className="sticky top-0 z-30 flex h-14 shrink-0 items-center justify-between gap-3 border-b border-border bg-background/95 px-4 backdrop-blur-xs sm:px-6">
          <div className="flex min-w-0 flex-1 items-center gap-3">
            <Button
              variant="ghost"
              size="icon-sm"
              className="lg:hidden"
              onClick={() => setMobileOpen(true)}
              aria-label="Open navigation"
            >
              <Menu className="h-4 w-4" />
            </Button>

            <form onSubmit={handleSearch} className="relative w-full max-w-md">
              <Search className="pointer-events-none absolute left-2.5 top-1/2 h-4 w-4 -translate-y-1/2 text-muted-foreground" />
              <Input
                type="search"
                value={searchValue}
                onChange={(e) => setSearchValue(e.target.value)}
                placeholder="Search files and folders..."
                className="h-8.5 bg-secondary/50 pl-8.5 text-sm"
                aria-label="Global search"
              />
            </form>
          </div>

          <div className="flex items-center gap-2">
            <Button size="sm" onClick={handleUpload} className="hidden sm:inline-flex">
              <Upload className="h-3.5 w-3.5" />
              <span>Upload</span>
            </Button>
            <Button
              size="icon-sm"
              onClick={handleUpload}
              className="sm:hidden"
              aria-label="Upload"
            >
              <Upload className="h-4 w-4" />
            </Button>

            <Button
              variant="ghost"
              size="icon-sm"
              onClick={toggleTheme}
              aria-label="Toggle color theme"
            >
              {theme === "dark" ? <Sun className="h-4 w-4" /> : <Moon className="h-4 w-4" />}
            </Button>

            <Button
              variant="ghost"
              size="icon-sm"
              aria-label="Notifications"
              onClick={() => toast.info("No new notifications.")}
            >
              <Bell className="h-4 w-4" />
            </Button>

            <Separator orientation="vertical" className="mx-1 h-5" />

            <DropdownMenu>
              <DropdownMenuTrigger asChild>
                <button
                  type="button"
                  className="flex items-center gap-2 rounded-md p-1 transition-colors hover:bg-accent focus-visible:outline-none focus-visible:ring-1 focus-visible:ring-ring cursor-pointer"
                  aria-label="User menu"
                >
                  <Avatar className="h-7 w-7">
                    <AvatarFallback>{getInitials(user?.displayName ?? "CV")}</AvatarFallback>
                  </Avatar>
                  <span className="hidden max-w-[120px] truncate text-sm font-medium md:inline">
                    {user?.displayName}
                  </span>
                </button>
              </DropdownMenuTrigger>
              <DropdownMenuContent align="end" className="w-56">
                <DropdownMenuLabel className="font-normal">
                  <div className="flex flex-col space-y-0.5">
                    <p className="text-sm font-medium text-foreground">{user?.displayName}</p>
                    <p className="truncate text-xs text-muted-foreground">{user?.email}</p>
                  </div>
                </DropdownMenuLabel>
                <DropdownMenuSeparator />
                <DropdownMenuItem onSelect={() => navigate("/settings")}>
                  <User className="h-4 w-4" />
                  <span>Profile &amp; Settings</span>
                </DropdownMenuItem>
                <DropdownMenuItem onSelect={() => navigate("/storage")}>
                  <HardDrive className="h-4 w-4" />
                  <span>Storage Usage</span>
                </DropdownMenuItem>
                <DropdownMenuSeparator />
                <DropdownMenuItem onSelect={() => void handleLogout()}>
                  <LogOut className="h-4 w-4" />
                  <span>Sign out</span>
                </DropdownMenuItem>
              </DropdownMenuContent>
            </DropdownMenu>
          </div>
        </header>

        {/* Workspace Content */}
        <main className="flex-1 overflow-y-auto px-4 py-6 sm:px-6 lg:px-8">
          <div className="mx-auto w-full max-w-7xl">{children}</div>
        </main>
      </div>
    </div>
  );
}
