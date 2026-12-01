# ClubRecruitment Backend — API Contract cho Frontend

> Tài liệu này mô tả **hợp đồng API** do Backend cung cấp. Backend không chứa code giao diện; Frontend tự triển khai màn hình dựa trên contract này.

## 1. Quy ước chung

| Mục | Giá trị |
|---|---|
| Base URL (dev) | `http://localhost:<port>` của `ClubRecruitment.API` |
| Định dạng | `application/json`, tên thuộc tính **camelCase** |
| Enum | Serialize dạng **chuỗi** (`"PASS"`, `"SHORT_TEXT"`, ...) |
| Thời gian | ISO-8601 **UTC** (hậu tố `...Utc`). Frontend tự đổi sang `Asia/Ho_Chi_Minh` khi hiển thị |
| CORS | Origin cấu hình bằng `Cors__AllowedOrigins`; header được phép: `Content-Type`, `Authorization`, `X-Application-Token` |
| Health | `GET /health` → `{ "status": "ok", "timestampUtc": "..." }` |

### 1.1 Xác thực

| Đối tượng | Cách gửi | Ghi chú |
|---|---|---|
| Ứng viên | Không đăng nhập. Các API tra cứu/chọn ca dùng header `X-Application-Token: <rawToken>` | Token gửi qua email dưới dạng `{PublicBaseUrl}/application-status#token=<rawToken>` (nằm trong **fragment** `#`, không đi vào log server). Frontend đọc `location.hash`, giữ trong bộ nhớ/sessionStorage, **không** gửi MSSV để thay token |
| Nhân sự CLB | `Authorization: Bearer <accessToken>` lấy từ `POST /api/auth/google` | Backend kiểm tra quyền trong DB ở **mọi request**; thu hồi quyền có hiệu lực ngay request kế tiếp |

Backend **không tin** `role`, `email`, `clubId` hay quyền do Frontend gửi; mọi quyền được tính từ DB.

### 1.2 Định dạng lỗi (ProblemDetails)

```json
{
  "status": 400,
  "detail": "Thông điệp mô tả (có thể thay đổi, không dùng để rẽ nhánh)",
  "instance": "/api/applications",
  "errorCode": "REQUIRED_QUESTION_UNANSWERED",
  "errors": { "Email": ["The Email field is not a valid e-mail address."] }
}
```

- Frontend **rẽ nhánh theo `errorCode`** (ổn định), không theo `detail`.
- `errors` chỉ có khi `errorCode = "VALIDATION_ERROR"` (lỗi DataAnnotations).
- HTTP status: `400` dữ liệu sai, `401` chưa đăng nhập/token sai, `403` không có quyền, `404` không tìm thấy/không thuộc phạm vi, `409` xung đột (trùng, hết chỗ, sai trạng thái: `CAMPAIGN_NOT_EDITABLE`, `INVALID_CAMPAIGN_TRANSITION`, `RESULT_ALREADY_PUBLISHED`, `EVALUATION_ALREADY_SUBMITTED`...).
- Các lỗi quyền theo phân công (`APPLICATION_NOT_ASSIGNED`, `SLOT_NOT_ASSIGNED`, `INTERVIEWER_NOT_ASSIGNED`, `CANNOT_EDIT_OTHER_EVALUATION`, `ROUND1_NOT_PASSED`) trả `403`.

---

## 2. API công khai (không cần đăng nhập)

### 2.1 CLB & đợt tuyển

| Method | Endpoint | Mục đích | Response |
|---|---|---|---|
| GET | `/api/clubs` | Danh sách CLB đang hoạt động | `ClubSummaryResponse[]` |
| GET | `/api/clubs/{clubId}` | Chi tiết CLB | `ClubDetailResponse` |
| GET | `/api/clubs/{clubId}/campaigns` | Đợt tuyển công khai của CLB | `PublicCampaignSummaryResponse[]` |
| GET | `/api/campaigns?clubId=` | Đợt tuyển công khai (lọc tùy chọn) | `PublicCampaignSummaryResponse[]` |
| GET | `/api/campaigns/{campaignId}` | **Chi tiết đợt tuyển + câu hỏi** cho form ứng tuyển | `PublicCampaignDetailResponse` |

`PublicCampaignDetailResponse`:

```json
{
  "id": "guid", "clubId": "guid", "clubSlug": "f-code", "clubName": "F-Code",
  "title": "Tuyển thành viên Gen 10", "description": "...", "requirements": "...",
  "openAtUtc": "2026-12-01T00:00:00Z", "closeAtUtc": "2026-12-15T16:59:59Z",
  "isAcceptingApplications": true,
  "termsVersion": "v1",
  "requiredConfirmationText": "I understand and accept the challenges and requirements of the F-Code recruitment process.",
  "rounds": [
    { "id": "guid", "roundType": "SCREENING", "roundOrder": 1, "title": "Xét hồ sơ", "description": null },
    { "id": "guid", "roundType": "INTERVIEW", "roundOrder": 2, "title": "Phỏng vấn", "description": null }
  ],
  "questions": [
    {
      "id": "guid", "campaignId": "guid", "prompt": "Vì sao bạn muốn tham gia?", "description": null,
      "questionType": "LONG_TEXT", "isRequired": true, "displayOrder": 1, "maxLength": 2000,
      "isActive": true, "options": []
    },
    {
      "id": "guid", "campaignId": "guid", "prompt": "Ban mong muốn", "description": null,
      "questionType": "SINGLE_CHOICE", "isRequired": true, "displayOrder": 2, "maxLength": null,
      "isActive": true,
      "options": [
        { "id": "guid", "value": "tech", "label": "Kỹ thuật", "displayOrder": 1 },
        { "id": "guid", "value": "media", "label": "Truyền thông", "displayOrder": 2 }
      ]
    }
  ]
}
```

- `questions` chỉ gồm câu hỏi **đang hoạt động**, đã sắp theo `displayOrder`.
- `questionType`: `SHORT_TEXT` | `LONG_TEXT` | `SINGLE_CHOICE` | `MULTIPLE_CHOICE`.
- Frontend hiển thị `requiredConfirmationText` nguyên văn ở bước xác nhận.

### 2.2 Nộp hồ sơ (một request duy nhất ở bước cuối)

`POST /api/applications` — Frontend tự quản lý 3 bước (thông tin → câu hỏi → xem lại & xác nhận). Backend **không lưu nháp**; chỉ lưu khi nhận request cuối hợp lệ.

Request `SubmitApplicationRequest`:

```json
{
  "campaignId": "guid",
  "fullName": "Nguyễn Văn A",
  "studentCode": "SE190001",
  "major": "Kỹ thuật phần mềm",
  "semester": "5",
  "email": "anv@fpt.edu.vn",
  "phoneNumber": "0901234567",
  "facebookUrl": "https://facebook.com/anv",
  "acceptedTerms": true,
  "answers": [
    { "questionId": "guid-long-text", "textAnswer": "Vì ..." },
    { "questionId": "guid-single", "selectedOptionValues": ["tech"] },
    { "questionId": "guid-multi", "selectedOptionValues": ["csharp", "design"] }
  ]
}
```

| Trường | Ràng buộc |
|---|---|
| `fullName` | bắt buộc, ≤ 200 |
| `studentCode` | bắt buộc, ≤ 50; duy nhất trong đợt (không phân biệt hoa/thường) |
| `major` | bắt buộc, ≤ 200 |
| `semester` | bắt buộc, ≤ 100 |
| `email` | bắt buộc, email hợp lệ, ≤ 256 |
| `phoneNumber` | bắt buộc, ≤ 30 |
| `facebookUrl` | bắt buộc, URL Facebook hợp lệ, ≤ 500 |
| `acceptedTerms` | phải là `true` |
| `answers[].textAnswer` | dùng cho `SHORT_TEXT`/`LONG_TEXT`; ≤ `maxLength` của câu hỏi |
| `answers[].selectedOptionValues` | dùng cho `SINGLE_CHOICE` (đúng 1 giá trị) / `MULTIPLE_CHOICE` (≥ 1, không trùng); mỗi giá trị phải là `options[].value` hợp lệ |

Response `201 Created` — `SubmitApplicationResponse`:

```json
{
  "applicationId": "guid", "campaignId": "guid",
  "clubName": "F-Code", "campaignTitle": "Tuyển thành viên Gen 10",
  "submittedAtUtc": "2026-12-01T08:00:00Z",
  "confirmationEmailSent": true,
  "message": "..."
}
```

- `confirmationEmailSent = false` nghĩa là **hồ sơ đã lưu** nhưng email gửi lỗi (sẽ được retry phía quản trị). Frontend không được báo "nộp thất bại" trong trường hợp này.
- Liên kết tra cứu (chứa token) chỉ gửi qua email, **không** trả trong response.

Lỗi:

| HTTP | errorCode | Ý nghĩa |
|---|---|---|
| 400 | `VALIDATION_ERROR` | Sai định dạng/thiếu trường (xem `errors`) |
| 400 | `MISSING_REQUIRED_FIELDS` | Thiếu trường thông tin ứng viên |
| 400 | `INVALID_EMAIL` / `INVALID_FACEBOOK_URL` | Email / link Facebook không hợp lệ |
| 400 | `TERMS_NOT_ACCEPTED` | Chưa đánh dấu xác nhận |
| 400 | `CAMPAIGN_NOT_ACCEPTING_APPLICATIONS` | Đợt chưa mở, đã đóng hoặc bị hủy |
| 400 | `REQUIRED_QUESTION_UNANSWERED` | Bỏ trống câu hỏi bắt buộc |
| 400 | `INVALID_QUESTION_FOR_CAMPAIGN` | `questionId` không thuộc đợt / không còn hoạt động |
| 400 | `ANSWER_TYPE_MISMATCH` | Gửi text cho câu chọn hoặc ngược lại; chọn >1 cho `SINGLE_CHOICE` |
| 400 | `ANSWER_TOO_LONG` | Vượt `maxLength` |
| 400 | `INVALID_CHOICE_OPTION` | Giá trị chọn không có trong danh sách |
| 400 | `DUPLICATE_QUESTION_ANSWER` / `DUPLICATE_SELECTED_OPTION` | Trả lời trùng câu hỏi / chọn trùng đáp án |
| 404 | `CAMPAIGN_NOT_FOUND` | Không có đợt tuyển |
| 409 | `DUPLICATE_STUDENT_CODE` | MSSV đã nộp trong đợt này |

### 2.3 Tra cứu hồ sơ bằng token

| Method | Endpoint | Auth | Mục đích |
|---|---|---|---|
| GET | `/api/applications/lookup` | header `X-Application-Token` | Tra cứu trạng thái (khuyến nghị) |
| POST | `/api/applications/lookup` | body `{ "token": "<rawToken>" }` | Phương án thay thế |

Response `LookupApplicationStatusResponse`:

```json
{
  "clubName": "F-Code", "campaignTitle": "...", "applicantFullName": "Nguyễn Văn A",
  "submittedAtUtc": "...",
  "currentStage": "SUBMITTED | INTERVIEW_INVITED | INTERVIEW_BOOKED | FINAL_PASSED | FINAL_FAILED",
  "screeningDecision": "PASS | FAIL | null",
  "finalDecision": "PASS | FAIL | null",
  "canBookInterview": true,
  "bookingDeadlineUtc": "... | null",
  "activeBooking": { "bookingId": "guid", "slotId": "guid", "startAtUtc": "...", "endAtUtc": "...", "mode": "ONLINE", "locationOrLink": "..." }
}
```

- `screeningDecision`/`finalDecision` là `null` khi **chưa công bố**. Không bao giờ chứa nhận xét nội bộ.
- Lỗi: `401 INVALID_OR_EXPIRED_LOOKUP_TOKEN`.

### 2.4 Chọn / đổi ca phỏng vấn (ứng viên)

Tất cả dùng header `X-Application-Token`.

| Method | Endpoint | Body | Response |
|---|---|---|---|
| GET | `/api/interview-slots/available` | — | `AvailableSlotForApplicantResponse[]` |
| POST | `/api/bookings` | `{ "slotId": "guid", "idempotencyKey": "uuid-tùy-chọn" }` | `201 BookingResponse` |
| POST | `/api/bookings/reschedule` | `{ "newSlotId": "guid", "reason": "...", "idempotencyKey": "uuid" }` | `200 BookingResponse` |

- Frontend nên sinh `idempotencyKey` (UUID) mỗi lần bấm xác nhận để bấm lặp/retry không tạo trùng.
- Đổi ca lỗi → ca cũ vẫn giữ nguyên.

Lỗi: `401 INVALID_OR_EXPIRED_LOOKUP_TOKEN`, `403 NOT_ELIGIBLE_FOR_BOOKING` (chưa PASS/công bố/được mời), `400 BOOKING_DEADLINE_EXPIRED`, `404 SLOT_NOT_FOUND`, `409 SLOT_NOT_OPEN` / `SLOT_CANCELLED`, `400 SLOT_CAMPAIGN_MISMATCH` / `SAME_SLOT_SELECTED`, `409 SLOT_FULL`, `409 ACTIVE_BOOKING_ALREADY_EXISTS`, `400 NO_ACTIVE_BOOKING`, `404 ACTIVE_BOOKING_NOT_FOUND`.

---

## 3. Đăng nhập nhân sự

| Method | Endpoint | Body | Response |
|---|---|---|---|
| POST | `/api/auth/google` | `{ "idToken": "<Google ID token từ Google Identity Services>" }` | `GoogleLoginResponse` |
| GET | `/api/auth/me` | — (Bearer) | `CurrentStaffResponse` |

```json
{
  "accessToken": "jwt", "expiresAtUtc": "...",
  "user": {
    "id": "guid", "email": "x@gmail.com", "fullName": "...", "isSystemAdmin": false, "lastLoginAtUtc": "...",
    "clubPermissions": [ { "clubId": "guid", "clubName": "F-Code", "role": "CLUB_MANAGER | RECRUITER | INTERVIEWER" } ]
  }
}
```

Lỗi: `400 GOOGLE_TOKEN_REQUIRED`, `400 GOOGLE_AUTH_NOT_CONFIGURED`, `401 INVALID_GOOGLE_TOKEN`, `401 GOOGLE_EMAIL_UNVERIFIED`, `403 GOOGLE_EMAIL_NOT_AUTHORIZED` (Gmail chưa được cấp quyền), `403 GOOGLE_SUBJECT_MISMATCH`, `403 STAFF_ACCOUNT_INACTIVE`, `403 STAFF_PERMISSION_REVOKED`, `400 JWT_NOT_CONFIGURED`.

Khi nhận `401`/`403 STAFF_PERMISSION_REVOKED` ở bất kỳ API quản trị nào, Frontend nên xóa phiên và đưa về màn hình đăng nhập.

---

## 4. API quản trị (Bearer bắt buộc)

Ký hiệu quyền: **SA** = System Admin, **CM** = CLUB_MANAGER, **R** = RECRUITER, **I** = INTERVIEWER (chỉ trong CLB của mình).

### 4.1 CLB & phân quyền Gmail

| Method | Endpoint | Quyền | Body / Ghi chú |
|---|---|---|---|
| POST | `/api/clubs` | SA | `{ slug, name, shortDescription?, description?, contactEmail? }` |
| PUT | `/api/clubs/{clubId}` | SA, CM | `{ name, shortDescription?, description?, contactEmail?, isActive }` |
| POST | `/api/access-control/permissions` | SA (cấp CM đầu tiên), CM (cấp R/I) | `{ clubId, email, role }` |
| POST | `/api/access-control/permissions/{permissionId}/revoke` | SA, CM | — |
| GET | `/api/access-control/clubs/{clubId}/permissions` | SA, CM | `ClubPermissionResponse[]` |

Lỗi: `SYSTEM_ADMIN_REQUIRED`, `CLUB_PERMISSION_DENIED`, `PERMISSION_ALREADY_EXISTS`, `PERMISSION_NOT_FOUND`, `INVALID_CLUB_ROLE`, `CLUB_SLUG_EXISTS`, `INVALID_CLUB_DATA`, `CLUB_NOT_FOUND`.

### 4.2 Đợt tuyển & câu hỏi

| Method | Endpoint | Quyền | Body / Ghi chú |
|---|---|---|---|
| GET | `/api/campaigns/manage?clubId=` | CM, R | `ManagedCampaignResponse[]` |
| GET | `/api/campaigns/manage/{campaignId}` | CM, R | Gồm `rounds` + toàn bộ `questions` (cả inactive) |
| POST | `/api/campaigns` | CM, R | `{ clubId, title, description?, requirements?, openAtUtc, closeAtUtc, screeningDescription?, interviewDescription? }` → tạo DRAFT với 2 vòng |
| PUT | `/api/campaigns/{campaignId}` | CM, R | `{ title, description?, requirements?, openAtUtc, closeAtUtc, screeningDescription?, interviewDescription? }` |
| POST | `/api/campaigns/{campaignId}/publish` \| `/close` \| `/cancel` | CM, R | Chuyển trạng thái `DRAFT → PUBLISHED → CLOSED`, hoặc `CANCELLED` |
| GET | `/api/campaigns/{campaignId}/questions` | CM, R | `CampaignQuestionResponse[]` |
| POST | `/api/campaigns/{campaignId}/questions` | CM, R | `UpsertCampaignQuestionRequest` |
| PUT | `/api/campaigns/{campaignId}/questions/{questionId}` | CM, R | `UpsertCampaignQuestionRequest` |
| DELETE | `/api/campaigns/{campaignId}/questions/{questionId}` | CM, R | Vô hiệu hóa mềm (`204`); câu trả lời cũ vẫn giữ snapshot |

`UpsertCampaignQuestionRequest`:

```json
{
  "prompt": "Ban mong muốn", "description": null,
  "questionType": "SINGLE_CHOICE", "isRequired": true, "displayOrder": 2, "maxLength": null,
  "options": [ { "value": "tech", "label": "Kỹ thuật", "displayOrder": 1 } ]
}
```

Lỗi: `CAMPAIGN_NOT_FOUND`, `CAMPAIGN_NOT_EDITABLE`, `INVALID_CAMPAIGN_WINDOW`, `INVALID_CAMPAIGN_TRANSITION`, `CAMPAIGN_TITLE_REQUIRED`, `CAMPAIGN_QUESTION_NOT_FOUND`, `QUESTION_PROMPT_REQUIRED`, `INVALID_QUESTION_TYPE`, `INVALID_QUESTION_MAX_LENGTH`, `CHOICE_OPTIONS_REQUIRED`, `OPTIONS_NOT_ALLOWED_FOR_TEXT_QUESTION`, `DUPLICATE_QUESTION_OPTION`, `INVALID_QUESTION_OPTION`.

### 4.3 Hồ sơ & vòng 1 (xét hồ sơ)

| Method | Endpoint | Quyền | Ghi chú |
|---|---|---|---|
| GET | `/api/applications/campaigns/{campaignId}` | CM, R (I: chỉ hồ sơ được phân công) | `ManagedApplicationResponse[]` |
| GET | `/api/applications/{applicationId}` | CM, R, I được phân công | `ManagedApplicationResponse` (kèm `answers` snapshot) |
| PUT | `/api/screening/applications/{applicationId}` | CM, R | `{ decision: "PENDING|PASS|FAIL", internalNote? }` |
| GET | `/api/screening/campaigns/{campaignId}` | CM, R | `ScreeningResultResponse[]` |
| POST | `/api/screening/campaigns/{campaignId}/publish` | CM, R | `{ bookingDeadlineUtc }` → công bố, tạo lời mời cho PASS, gửi email (lỗi email không rollback) |

`ManagedApplicationResponse.answers[]` (snapshot tại thời điểm nộp — không đổi khi câu hỏi bị sửa sau này):

```json
{
  "questionId": "guid", "questionPrompt": "Ban mong muốn", "questionType": "SINGLE_CHOICE",
  "isRequired": true, "displayOrder": 2, "answerText": null,
  "selectedOptions": [ { "value": "tech", "label": "Kỹ thuật" } ],
  "availableOptionsAtSubmission": [ { "value": "tech", "label": "Kỹ thuật" }, { "value": "media", "label": "Truyền thông" } ]
}
```

Lỗi: `APPLICATION_NOT_FOUND`, `APPLICATION_NOT_ASSIGNED`, `INVALID_DECISION`, `RESULT_ALREADY_PUBLISHED`, `INVALID_BOOKING_DEADLINE`, `ROUND_NOT_FOUND`.

### 4.4 Ca phỏng vấn, phân công, booking

| Method | Endpoint | Quyền | Body |
|---|---|---|---|
| POST | `/api/interview-slots` | CM, R | `{ campaignId, startAtUtc, endAtUtc, mode: "ONLINE|OFFLINE", locationOrLink, capacity }` |
| PUT | `/api/interview-slots/{slotId}` | CM, R | `{ startAtUtc, endAtUtc, mode, locationOrLink, capacity, status }` |
| POST | `/api/interview-slots/{slotId}/cancel` | CM, R | — |
| GET | `/api/interview-slots/campaigns/{campaignId}` | CM, R | `InterviewSlotResponse[]` |
| POST | `/api/interviewer-assignments` | CM, R | `{ slotId, interviewerUserId, applicationId? }` |
| POST | `/api/interviewer-assignments/{assignmentId}/revoke` | CM, R | — |
| GET | `/api/interviewer-assignments/my-schedule` | I | Lịch của tôi |
| GET | `/api/interviewer-assignments/slots/{slotId}` | CM, R | — |
| GET | `/api/bookings/slots/{slotId}` | CM, R, I được phân công | `BookingResponse[]` |
| GET | `/api/bookings/applications/{applicationId}/history` | CM, R | `BookingHistoryResponse[]` |
| PUT | `/api/bookings/{bookingId}/attendance` | CM, R, I được phân công | `{ attendanceStatus }` |

Lỗi: `INVALID_SLOT_WINDOW`, `INVALID_SLOT_CAPACITY`, `SLOT_LOCATION_REQUIRED`, `SLOT_NOT_FOUND`, `INTERVIEWER_NOT_FOUND`, `TARGET_NOT_INTERVIEWER`, `INTERVIEWER_SCHEDULE_CONFLICT`, `ASSIGNMENT_ALREADY_EXISTS`, `ASSIGNMENT_NOT_FOUND`, `INVALID_ASSIGNMENT_APPLICATION`, `SLOT_NOT_ASSIGNED`, `BOOKING_NOT_FOUND`, `INVALID_ATTENDANCE_STATUS`.

### 4.5 Đánh giá phỏng vấn & quyền xem nhận xét

| Method | Endpoint | Quyền | Body |
|---|---|---|---|
| POST | `/api/evaluations/campaigns/{campaignId}/criteria` | CM, R | `{ name, description?, minScore, maxScore, weight, displayOrder }` |
| GET | `/api/evaluations/campaigns/{campaignId}/criteria` | CM, R, I | — |
| POST | `/api/evaluations` | I được phân công | `{ applicationId, overallComment?, submit, details: [{ criterionId, score, comment? }] }` |
| PUT | `/api/evaluations/{evaluationId}` | Người tạo phiếu | `{ overallComment?, submit, details }` |
| GET | `/api/evaluations/applications/{applicationId}` | Theo quyền xem | Chỉ trả phiếu người gọi được phép xem |
| POST | `/api/evaluations/view-permissions` | CM | `{ campaignId, viewerUserId, slotId?, evaluationId? }` |
| POST | `/api/evaluations/view-permissions/{viewPermissionId}/revoke` | CM | — |
| GET | `/api/evaluations/campaigns/{campaignId}/export` | CM, R | `text/csv`, đã lọc theo quyền xem |

Lỗi: `INVALID_CRITERION`, `INVALID_CRITERION_RANGE`, `INVALID_CRITERION_WEIGHT`, `CRITERION_NAME_REQUIRED`, `SCORE_OUT_OF_RANGE`, `DUPLICATE_CRITERION_SCORE`, `EMPTY_EVALUATION_DETAILS`, `EVALUATION_ALREADY_SUBMITTED`, `CANNOT_EDIT_OTHER_EVALUATION`, `EVALUATION_NOT_FOUND`, `INTERVIEWER_NOT_ASSIGNED`, `INVALID_VIEWER_ROLE`, `VIEW_PERMISSION_NOT_FOUND`.

### 4.6 Kết quả vòng 2 & thống kê

| Method | Endpoint | Quyền | Body |
|---|---|---|---|
| GET | `/api/results/campaigns/{campaignId}/round2-summary` | CM, R | Tổng hợp điểm (chỉ từ phiếu được phép xem) |
| PUT | `/api/results/applications/{applicationId}/round2` | CM, R | `{ decision, internalNote? }` |
| POST | `/api/results/campaigns/{campaignId}/round2/publish` | CM, R | Công bố kết quả cuối |
| POST | `/api/results/round-results/{roundResultId}/override` | CM | `{ newDecision, reason }` (bắt buộc lý do) |
| GET | `/api/results/round-results/{roundResultId}/history` | CM, R | Lịch sử sửa kết quả đã công bố |
| GET | `/api/results/campaigns/{campaignId}/statistics` | CM, R | `CampaignStatisticsResponse` |

Thống kê: mỗi tỷ lệ trả kèm tử số/mẫu số; khi mẫu số = 0 trả trạng thái `"Chưa có dữ liệu"` thay vì `0%`.

Lỗi: `ROUND1_NOT_PASSED`, `RESULT_NOT_FOUND`, `RESULT_NOT_PUBLISHED`, `SAME_DECISION`, `OVERRIDE_REASON_REQUIRED`.

### 4.7 Email & Google Calendar

| Method | Endpoint | Quyền | Ghi chú |
|---|---|---|---|
| GET | `/api/email-deliveries/clubs/{clubId}?status=` | CM, R | Theo dõi `PENDING/SENT/FAILED` |
| POST | `/api/email-deliveries/{emailDeliveryId}/retry` | CM, R | Retry có deduplication |
| PUT | `/api/calendar/clubs/{clubId}/config` | CM | `{ googleCalendarId, syncEnabled, autoCreateGoogleMeet, manualDefaultMeetingLink? }` |
| GET | `/api/calendar/clubs/{clubId}/config` | CM, R | — |
| POST | `/api/calendar/slots/{slotId}/sync` | CM, R | Đồng bộ sự kiện/Meet cho ca |
| POST | `/api/calendar/events/{syncEventId}/retry` | CM, R | Retry idempotent |
| GET | `/api/calendar/clubs/{clubId}/events` | CM, R | Trạng thái đồng bộ |

Lỗi: `EMAIL_DELIVERY_NOT_FOUND`, `CALENDAR_CONFIG_MISSING`, `CALENDAR_ID_REQUIRED`, `CALENDAR_EVENT_NOT_FOUND`. Lỗi Google/SMTP **không** làm mất hồ sơ, quyết định hay lịch đã lưu.

---

## 5. Mã lỗi chung

`VALIDATION_ERROR`, `BAD_REQUEST`, `UNAUTHENTICATED`, `UNAUTHORIZED`, `FORBIDDEN`, `NOT_FOUND`, `CONFLICT`, `STAFF_NOT_FOUND`, `EMAIL_REQUIRED`.
