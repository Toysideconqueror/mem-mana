"use client";

import { useCallback, useEffect, useState } from "react";
import { RoleGuard } from "@/components/ui/RoleGuard";
import { RoleBadge } from "@/components/ui/StatusBadge";
import { accessControlApi, ApiError, clubsApi } from "@/lib/api/client";
import type { ClubDto, UserAdminDto, UserRole } from "@/types/api";

const ALL_ROLES: UserRole[] = ["Admin", "ClubManager", "Interviewer", "Applicant"];

export default function AdminUsersPage() {
  const [users, setUsers] = useState<UserAdminDto[]>([]);
  const [clubs, setClubs] = useState<ClubDto[]>([]);
  const [drafts, setDrafts] = useState<Record<string, { role: UserRole; clubId: string }>>({});
  const [loading, setLoading] = useState(true);
  const [savingId, setSavingId] = useState<string | null>(null);
  const [message, setMessage] = useState<{ type: "ok" | "err"; text: string } | null>(null);

  const load = useCallback(async () => {
    try {
      const [userList, clubList] = await Promise.all([
        accessControlApi.listUsers(),
        clubsApi.list(),
      ]);
      setUsers(userList);
      setClubs(clubList);
      const map: Record<string, { role: UserRole; clubId: string }> = {};
      for (const u of userList) {
        map[u.id] = { role: u.role, clubId: u.clubId ?? "" };
      }
      setDrafts(map);
    } catch (err) {
      setMessage({
        type: "err",
        text: err instanceof Error ? err.message : "Không thể tải danh sách người dùng.",
      });
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    void load();
  }, [load]);

  const handleSave = async (userId: string) => {
    const draft = drafts[userId];
    if (!draft) return;
    setSavingId(userId);
    setMessage(null);
    try {
      const needsClub = draft.role === "ClubManager" || draft.role === "Interviewer";
      await accessControlApi.assignRole(userId, {
        role: draft.role,
        clubId: needsClub ? draft.clubId || null : null,
      });
      setMessage({ type: "ok", text: "Đã cập nhật quyền người dùng thành công." });
      await load();
    } catch (err) {
      setMessage({
        type: "err",
        text: err instanceof ApiError ? err.message : "Cập nhật quyền thất bại.",
      });
    } finally {
      setSavingId(null);
    }
  };

  return (
    <RoleGuard allowedRoles={["Admin"]}>
      <div className="cp-stack">
        <div>
          <p className="cp-eyebrow">Admin · Phân quyền hệ thống</p>
          <h1 style={{ margin: "0.2rem 0 0" }}>Quản lý người dùng &amp; 4 vai trò</h1>
        </div>

        {message && (
          <div className={`cp-alert ${message.type === "ok" ? "cp-alert-ok" : "cp-alert-danger"}`}>
            {message.text}
          </div>
        )}

        {loading ? (
          <div className="cp-card"><p className="muted">Đang tải danh sách tài khoản...</p></div>
        ) : (
          <div className="cp-card cp-table-wrap">
            <table className="cp-table">
              <thead>
                <tr>
                  <th>Người dùng</th>
                  <th>Vai trò hiện tại</th>
                  <th>Gán vai trò mới</th>
                  <th>CLB phụ trách</th>
                  <th>Lưu</th>
                </tr>
              </thead>
              <tbody>
                {users.map((u) => {
                  const draft = drafts[u.id] ?? { role: u.role, clubId: u.clubId ?? "" };
                  const needsClub = draft.role === "ClubManager" || draft.role === "Interviewer";
                  return (
                    <tr key={u.id}>
                      <td>
                        <strong>{u.fullName}</strong>
                        <div className="muted xsmall">{u.email}</div>
                      </td>
                      <td>
                        <RoleBadge role={u.role} />
                        {u.clubName && <div className="muted xsmall">{u.clubName}</div>}
                      </td>
                      <td>
                        <select
                          className="cp-select"
                          value={draft.role}
                          onChange={(e) =>
                            setDrafts((prev) => ({
                              ...prev,
                              [u.id]: { ...draft, role: e.target.value as UserRole },
                            }))
                          }
                        >
                          {ALL_ROLES.map((r) => (
                            <option key={r} value={r}>{r}</option>
                          ))}
                        </select>
                      </td>
                      <td>
                        <select
                          className="cp-select"
                          disabled={!needsClub}
                          value={needsClub ? draft.clubId : ""}
                          onChange={(e) =>
                            setDrafts((prev) => ({
                              ...prev,
                              [u.id]: { ...draft, clubId: e.target.value },
                            }))
                          }
                        >
                          <option value="">— Chọn CLB —</option>
                          {clubs.map((c) => (
                            <option key={c.id} value={c.id}>{c.name}</option>
                          ))}
                        </select>
                      </td>
                      <td>
                        <button
                          type="button"
                          className="cp-btn cp-btn-primary cp-btn-sm"
                          disabled={savingId === u.id}
                          onClick={() => void handleSave(u.id)}
                        >
                          {savingId === u.id ? "Đang lưu..." : "Lưu"}
                        </button>
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        )}
      </div>
    </RoleGuard>
  );
}
