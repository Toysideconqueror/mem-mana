1. Phạm vi SRS & Phân lane cho 3 người
Hưng giữ trục nghiệp vụ đường găng và khó nhất (nền tảng, xác thực Google, hồ sơ ứng viên, đặt/đổi ca có tranh chấp sức chứa, chấm điểm và kết quả vòng 2). Duy giữ các module hỗ trợ và tạo bảng sớm để Hưng không bị chờ, đồng thời phụ trách luồng theo dõi gửi email (T19) và thống kê (T21). Thiên Ý gom toàn bộ việc điều phối, cấu hình môi trường ngoài và QA ở giai đoạn A để 2 bạn Backend tập trung 100% vào code, rồi dứt điểm toàn bộ Frontend ở giai đoạn B.

Thành viên	Lane phụ trách	Danh sách Task SRS	Ước lượng
Hưng	BE: Nền tảng, Auth, Hồ sơ, Đặt/Đổi ca, Đánh giá, Vòng 2, Deploy	P0 (T0, T1, T2, schema T6) · T3, T5 · T8, T9 · T14, T15 · cập nhật lọc quyền T8 sau T13 · T16, T17, T18 · Deploy Render + Neon	~14 giờ
Duy	BE: Phân quyền, Ca phỏng vấn, Vòng 1, Phân công, Đợt tuyển, Email Delivery, Thống kê	T4 · T12 · T10, T11 · T13 · T19 (bảng EmailDelivery + retry) · API T6, T7 · T21 · Bộ test .http	~10–11 giờ
Thiên Ý	Điều phối, Hạ tầng Google/Email, Review, QA Swagger → Toàn bộ Frontend	Viết AGENTS.md/CLAUDE.md + PR template · Tạo Google OAuth Client ID + Test Users · Cấu hình dịch vụ gửi email HTTP + biến môi trường · Review & test Swagger từng PR · Sau M3: Toàn bộ Frontend Next.js 15	~3–4 giờ (GĐ A) + ~9 giờ (GĐ B)
Phạm vi bắt buộc vs. có điều kiện:

Bắt buộc hoàn thành 100% (T0–T19, T21): Đủ toàn bộ quy trình 2 vòng, 5 loại email tự động có lưu trạng thái & retry không gửi trùng (EmailDelivery), phân quyền chặt cho cả 4 vai trò (kể cả quyền xem nhận xét của Ban tuyển ở T17) và thống kê toàn phễu.

Có điều kiện theo thời gian & Google Workspace credential (T20 — Google Calendar & Meet): Mặc định ca phỏng vấn ở T12 hỗ trợ nhập link Google Meet thủ công. T20 chỉ triển khai sau khi T14–T15 (Booking) và T19 (Email) đã xong; nếu chưa có quyền/credential Google Workspace thật, chỉ hoàn thiện cấu hình mẫu (appsettings.Example.json), không giả lập chạy thật và ghi rõ lý do trong báo cáo bàn giao cuối dự án.

Cân tải động: Nếu Duy xong sớm hơn dự kiến, Duy nhận T18 (Kết quả vòng 2) từ Hưng sau khi Hưng merge T16–T17.

2. Lịch triển khai theo giờ (H0–H24)
H0 là thời điểm bắt đầu triển khai (các khung giờ có thể tách thành nhiều buổi làm việc).

Giai đoạn A: Backend & QA API (H0–H13)
Khung giờ	Hưng	Duy	Thiên Ý
H0–H2 (→ M0)	P0: T0 khảo sát repo · T1 solution, AppDbContext, middleware lỗi chuẩn, UTC, Swagger, CI, ClubAccessService, IEmailSender nhận sẵn EmailType + IdempotencyKey (ghi log ở dev), POST /api/dev/login (chỉ Development) · T2 migration AddClubs · Schema T6 migration AddRecruitmentCampaigns · Seed dữ liệu mẫu lúc chạy app (2 CLB + 1 đợt mở), bật bằng biến Seed__DemoData · Deploy khung lên Render + Neon	Cài .NET 10 + Postgres local, đọc kỹ SRS T4, T10–T13, T19. Chuẩn bị sẵn entity & config T4 trên nhánh local, chờ P0 merge để rebase	Viết AGENTS.md/CLAUDE.md + PR template. Tạo Google OAuth Client ID, thêm danh sách Test Users. Chốt & tạo tài khoản dịch vụ gửi email HTTP (hộp thư chung CLB). Lập appsettings.Example.json và danh sách biến môi trường
H2–H5 (→ M1)	T3 ASP.NET Core Identity + GET /api/me · T5 Google Sign-In (rebase ngay sau khi T4 merge; xác minh ID token, đọc quyền từ DB)	T4 cấp/thu hồi quyền nhân sự (PR trước H3.5) · T12 ca phỏng vấn (PR schema InterviewSlot trước H5, tiếp theo PR API)	Review PR T3–T5, T12. Dùng trang HTML nhỏ lấy Google ID token test đăng nhập thật, test thu hồi quyền chặn ngay lập tức
H5–H9 (→ M2)	T8 nộp hồ sơ (PR schema Application trước H5.5, sau đó PR API) · T9 token tra cứu (chỉ lưu hash, gửi mail xác nhận) · T14 chọn ca (khóa dòng chống vượt sức chứa, kích hoạt email xác nhận ca)	T10, T11 bảng RoundResult (dùng chung cho V1 & V2), chấm V1, công bố V1 & InterviewInvitation (PR schema trước H6.5, kích hoạt email PASS/FAIL) · T13 phân công người phỏng vấn + chặn trùng giờ (PR trước H9)	Review PR. Test toàn bộ luồng ứng viên qua Swagger: nộp hồ sơ, kiểm tra validate 7 trường + checkbox + trùng MSSV, tra cứu bằng X-Access-Token, test đua 2 request chọn ca cuối cùng
H9–H13 (→ M3)	Cập nhật lọc quyền INTERVIEWER cho API T8 sau khi T13 merge · T15 đổi ca trong transaction + BookingHistory + email đổi ca · T16 tiêu chí & phiếu đánh giá (nháp/gửi, chặn sửa phiếu người khác) · T17 quyền xem nhận xét cho cả INTERVIEWER và RECRUITER · T18 tổng hợp & chốt V2 + lịch sử sửa sau công bố + email kết quả cuối · Apply migration lên Neon, deploy BE thật	T19 bảng EmailDelivery + gắn nối vào IEmailSender (idempotency chống gửi trùng, API xem log & retry) · API T6 (nháp, sửa, công khai, đóng, hủy) + T7 public · T21 thống kê toàn phễu · Viết bộ test .http cho toàn bộ API	Review PR. Test chặt bảo mật T16–T18 (403 khi xem phiếu ngoài quyền, link ứng viên không lộ điểm/ghi chú, sửa sau công bố bắt buộc lý do). Chốt Swagger bản M3 và sinh TypeScript types bằng openapi-typescript
Giai đoạn B: Frontend, Tích hợp & Demo (H13–H24)
Khung giờ	Thiên Ý	Hưng	Duy
H13–H16	Khung Next.js 15 App Router + xử lý lỗi theo mã + format giờ local. Trang public & ứng viên: danh sách/chi tiết CLB, đợt tuyển mở, form nộp hồ sơ (đúng 7 trường + checkbox động), trang tra cứu /status#t=<token>, chọn & đổi ca	Sửa lỗi BE theo phản hồi của FE. Bắt đầu T20 (Calendar/Meet) nếu đã có credential Workspace và còn dư giờ	Sửa lỗi BE, review PR FE, kiểm tra log EmailDelivery trên bản Render
H16–H20	Trang nhân sự: đăng nhập Google (GIS), màn hình chặn khi chưa cấp quyền/bị thu hồi, quản lý quyền CLB, CRUD & chuyển trạng thái đợt tuyển, duyệt/công bố V1, quản lý ca & phân công người phỏng vấn	Như trên; hoàn thiện hoặc chốt phạm vi T20	Như trên; hỗ trợ test các ca biên trên API
H20–H22	Portal Người phỏng vấn ("Lịch của tôi", xem hồ sơ được giao, form chấm điểm nháp/nộp), trang tổng hợp & chốt V2 (kèm modal sửa sau công bố có lý do + lịch sử), Dashboard thống kê, màn hình theo dõi & Retry Email	Deploy FE lên Vercel, cấu hình CORS và Authorized JavaScript Origins trên Google OAuth	Chạy kịch bản test E2E toàn luồng trên bản deploy thật (Vercel + Render + Neon)
H22–H24	Ghép nối cuối, chỉnh sửa UI/UX và hiển thị lỗi	Xử lý sự cố deploy/env, gọi /health giữ Render ấm	Ghi nhận bug, kiểm tra chéo checklist bàn giao
H23: Cả nhóm chạy diễn tập demo trọn vẹn 1 lượt: Nộp hồ sơ → Nhận email & tra cứu → Chấm & công bố V1 → Nhận mail mời → Chọn ca → Đổi ca → Phân công → Chấm điểm → Tổng hợp & công bố V2 → Sửa sau công bố có lý do → Xem thống kê & lịch sử email.

Phương án rút gọn xuống ~20 giờ: Thiên Ý bắt đầu làm khung Next.js và toàn bộ luồng Public + Ứng viên ngay từ M2 (H9) vì các API T2, T7 (hoặc seed), T8, T9, T14 đã merge.

3. Cơ chế chống nghẽn & Bảng hạn mở PR
Hai người Backend chỉ cần chờ đúng bảng có khóa ngoại, tuyệt đối không chờ nhau làm xong toàn bộ Controller/Service:

Schema trước, API sau: Với các bảng người kia cần tham chiếu (ClubUserPermission, InterviewSlot, Application, InterviewInvitation, InterviewAssignment), chủ task tách 1 PR nhỏ chỉ gồm Entity + IEntityTypeConfiguration + Migration, mở và merge trong 30–45 phút đầu, rồi mới làm Service/Controller ở PR thứ hai. Mỗi migration vẫn chỉ chứa đúng bảng của task đó.

Đăng nhập giả lập cục bộ: P0 cung cấp POST /api/dev/login { email } chỉ được đăng ký khi app.Environment.IsDevelopment() để cấp JWT cho email đã seed. Duy viết toàn bộ API có kiểm tra quyền qua ClubAccessService ngay từ H2 mà không phải chờ T5 hoàn thành.

Seed dữ liệu mẫu từ P0 (chạy lúc khởi động app, không nằm trong migration; mặc định bật ở Development, chỉ bật trên Render khi cần dữ liệu demo qua biến Seed__DemoData): Seed sẵn 2 CLB, 1 đợt tuyển đang mở (có sẵn 2 vòng SCREENING, INTERVIEW) và email SYSTEM_ADMIN đọc từ biến môi trường, giúp T6 làm sau cùng vẫn không chặn ai.

Cập nhật quyền chéo T13 → T8: Ngay khi Duy merge T13 (InterviewAssignment), Hưng lập tức bổ sung bộ lọc quyền cho INTERVIEWER vào GET /api/campaigns/{id}/applications và GET /api/applications/{id} để đảm bảo người phỏng vấn chỉ thấy hồ sơ thuộc ca mình được phân công.

Chốt hợp đồng API tại Mục 5: Mọi thay đổi về route, HTTP status hoặc field bắt buộc phải cập nhật đồng thời vào Mục 5 trong cùng PR và thông báo ngay cho Thiên Ý.

Cơ chế nhận thay (SLA 30 phút): Quá hạn mở PR 30 phút mà chưa có PR, người ở cột "Người nhận thay" kế thừa trực tiếp từ nhánh đang làm dở; chủ task cũ chuyển sang task kế tiếp. Thiên Ý theo dõi mốc thời gian này.

Mốc / Task	Chủ task	Hạn mở PR	Ai đang chờ	Người nhận thay
P0 nền tảng (T0–T2, schema T6)	Hưng	H2.0	Duy	Duy (Thiên Ý hỗ trợ cấu hình)
T4 quyền nhân sự	Duy	H3.5	Hưng (T5)	Hưng
T12 schema InterviewSlot	Duy	H5.0	Hưng (T14)	Hưng
T8 schema Application	Hưng	H5.5	Duy (T10)	Duy
T11 schema InterviewInvitation	Duy	H6.5	Hưng (T14)	Hưng
T13 phân công InterviewAssignment	Duy	H9.0	Hưng (T16–T17, lọc T8)	Hưng
Backend hoàn tất (M3)	Hưng + Duy	H13.0	Thiên Ý (FE)	Giữ T19 bản gọn; bỏ T20; làm T21 song song với FE
4. Quyết định kiến trúc, dữ liệu & bảo mật (Chuẩn 100% SRS)
Cấu trúc mã nguồn & Quy ước code
Repository: Dùng lại mem-mana để giữ sẵn kết nối Vercel/Render. Gắn tag v1-demo cho main hiện tại trước khi PR P0 thay backend/ cũ bằng kiến trúc mới; thay frontend/ khi Thiên Ý bắt đầu Giai đoạn B.

Kiến trúc Backend: Một project duy nhất backend/src/ClubPass.Api/, tuân thủ đúng luồng Controller → Service → DbContext/Infrastructure → PostgreSQL. Không chia nhiều tầng Clean Architecture, không tạo Handler/Result/Validator riêng lẻ, không tạo file rỗng hay interface placeholder.

Chia thư mục theo Feature: Features/<Feature>/ gồm <Feature>Controller.cs, <Feature>Service.cs, Entity + IEntityTypeConfiguration, và đúng 2 file DTO là Requests.cs và Responses.cs. AppDbContext dùng ApplyConfigurationsFromAssembly để tránh conflict khi 2 người thêm bảng. Common/ (lỗi chuẩn, timezone, ClubAccessService) và Infrastructure/ (Email, Google) do Hưng khởi tạo ở P0.

Không trả EF Entity trực tiếp ra API: Mọi endpoint đều map qua DTO trong Responses.cs.

Chuẩn hóa lỗi API: Mọi lỗi trả JSON thống nhất { "code": "ERROR_CODE", "message": "...", "details": ... } với mã lỗi ổn định (CAMPAIGN_CLOSED, DUPLICATE_STUDENT_ID, CONSENT_REQUIRED, SLOT_FULL, INTERVIEWER_TIME_CONFLICT, PERMISSION_REVOKED, EVALUATION_FORBIDDEN...) để FE xử lý chính xác.

Thời gian: Lưu 100% bằng UTC (timestamp with time zone trong PostgreSQL), chỉ convert hiển thị theo múi giờ cấu hình (Asia/Ho_Chi_Minh) ở tầng hiển thị/email.

Quy tắc Database Code First & Bảo toàn dữ liệu
Tách migration đúng phạm vi: Dù P0 tạo sớm schema T6 để chống nghẽn, vẫn phải tách làm 2 migration độc lập: AddClubs (chỉ bảng Club) rồi mới đến AddRecruitmentCampaigns (chỉ RecruitmentCampaign, CampaignRound).

Không auto-migrate ở Production: Tắt hoàn toàn tự động migrate khi ứng dụng khởi động trên Render. Hưng đọc kỹ file migration, kiểm tra không thừa bảng/cột rồi chạy dotnet ef database update thủ công lên Neon.

Không xóa cứng dữ liệu nghiệp vụ: Cấm tuyệt đối lệnh xóa vật lý (Remove()) đối với Application, RoundResult, InterviewSlot, InterviewAssignment, InterviewBooking, InterviewEvaluation, EvaluationDetail. Hủy ca và hủy phân công thực hiện bằng cập nhật trạng thái (CANCELLED).

Thiết kế tái sử dụng RoundResult: Bảng RoundResult tạo ở T10 phải có cột RoundType (SCREENING | INTERVIEW), Decision (PENDING | PASS | FAIL), Note, IsPublished, PublishedAt, PublishedBy để T18 tái sử dụng trực tiếp mà không phải sửa phá vỡ schema. Lịch sử sửa kết quả sau khi công bố lưu riêng ở bảng RoundResultHistory (RoundResultId, OldDecision, NewDecision, Reason, ChangedBy, ChangedAt).

Bảo mật, Google Sign-In & Phân quyền nhân sự
4 vai trò hệ thống: SYSTEM_ADMIN (đọc từ biến môi trường, cấp CLUB_MANAGER đầu tiên), CLUB_MANAGER (cấp/thu hồi RECRUITER, INTERVIEWER trong CLB mình), RECRUITER (Ban tuyển), INTERVIEWER (Người phỏng vấn).

Xác thực Google phía Backend: FE lấy ID Token qua Google Identity Services (chỉ dùng scope openid email profile) và gửi tới POST /api/auth/google. Backend xác minh chữ ký bằng Google.Apis.Auth, chuẩn hóa email, kiểm tra tài khoản và quyền hợp lệ trong DB (ClubUserPermission đang ACTIVE hoặc thuộc SYSTEM_ADMIN), sau đó mới cấp JWT ngắn hạn.

Chặn ngay khi thu hồi quyền: Mọi request quản trị đều truy vấn lại quyền thực tế trong DB qua ClubAccessService — không tin email, role hay clubId trong payload FE hay claim tĩnh trong JWT. Thu hồi quyền có hiệu lực ở ngay request tiếp theo.

Quyền xem nhận xét phỏng vấn (T17):

Ứng viên: tuyệt đối không bao giờ thấy điểm hay nhận xét.

INTERVIEWER: chỉ xem và chỉnh sửa phiếu do chính mình tạo trong ca được phân công; cấm sửa phiếu của người phỏng vấn khác.

CLUB_MANAGER: xem toàn bộ phiếu thuộc CLB mình quản lý.

RECRUITER: chỉ xem các phiếu thuộc đợt tuyển/phạm vi được cấp quyền trong bảng EvaluationViewPermission (do CLUB_MANAGER cấp/thu hồi). Toàn bộ API đọc phiếu (T17), tổng hợp V2 (T18) và xuất dữ liệu đều dùng chung 1 hàm kiểm tra quyền này. Theo SRS Task 17, bảng này chỉ được tạo vì InterviewAssignment không biểu diễn được quyền xem của RECRUITER; mô tả PR T17 phải ghi rõ lý do đó.

Quyền sửa kết quả V2 sau công bố (T18): Chỉ CLUB_MANAGER được sửa kết quả đã công bố, bắt buộc truyền reason (không rỗng) và tự động ghi vào RoundResultHistory.

Nghiệp vụ Ứng viên & Token tra cứu
Đúng 7 trường + Checkbox bắt buộc (T8): FullName (Họ và tên), StudentId (MSSV), Major (Ngành), Semester (Kì học), Email, PhoneNumber (Số điện thoại), FacebookUrl (Link Facebook). Cấm tự thêm ngày sinh, giới tính, ảnh đại diện, mật khẩu, khoa, lớp.

Lưu dấu vết đồng ý checkbox: Nội dung chuẩn "I understand and accept the challenges and requirements of the [Club Name] recruitment process.". Bắt buộc lưu ConsentVersion, ConsentText và ConsentedAt (UTC).

Bảo mật token tra cứu (T9): Sinh token ngẫu nhiên bằng RandomNumberGenerator (32 bytes base64url), chỉ lưu hash SHA-256 + ExpiresAt trong ApplicationAccessToken. Gửi ứng viên qua URL fragment /status#t=<token> (trình duyệt không gửi phần sau # lên server log), FE gửi lại qua header X-Access-Token. Tuyệt đối không ghi token gốc ra log và không cho tra cứu bằng MSSV/mã hồ sơ công khai.

Dịch vụ ngoài (Email, Calendar/Meet) & Frontend
Email qua HTTP API (T19): Render free chặn cổng SMTP nên bắt buộc gửi qua HTTP API (Brevo, Resend hoặc Gmail API chỉ dùng scope gmail.send — không yêu cầu quyền đọc hộp thư). Dùng hộp thư chung của CLB/đơn vị, không gắn Gmail cá nhân nhân viên. Mọi giao dịch gửi email ghi nhận vào EmailDelivery với IdempotencyKey duy nhất (retry không tạo email trùng); lỗi gửi mail chỉ lưu trạng thái FAILED + lý do, tuyệt đối không làm rollback hồ sơ, kết quả hay booking. Chữ ký IEmailSender (EmailType, IdempotencyKey) chốt từ P0, nên T19 chỉ thay phần triển khai bên trong, không phải sửa code gọi email ở T8, T11, T14, T15, T18.

Google Calendar & Meet (T20): Link Meet nhập tay ở T12 là cơ chế mặc định. Khi triển khai T20, tạo bảng cấu hình Calendar của CLB + bảng CalendarSyncEvent (PENDING/SUCCESS/FAILED, IdempotencyKey), hỗ trợ tạo/cập nhật/hủy sự kiện khi đặt/đổi/hủy ca, retry an toàn, lỗi Google không làm mất booking.

Không commit secret: Toàn bộ Google Client ID/Secret, khóa API Email, JWT Signing Key, Connection String Neon chỉ nạp qua biến môi trường; repo chỉ lưu appsettings.Example.json.

Frontend: Next.js 15 App Router + TypeScript + pnpm. Sinh API client types trực tiếp từ OpenAPI/Swagger bằng openapi-typescript.

5. Hợp đồng API đầy đủ (T0–T21)
Route /api/public/* không yêu cầu đăng nhập; các route quản trị yêu cầu JWT nhân sự và lọc chặt theo quyền CLB / đợt tuyển / phân công.

Task	Chủ	Method & Route	Ràng buộc nghiệp vụ & Tích hợp chính
T1	Hưng	GET /health	Kiểm tra app sống và kết nối PostgreSQL
T2	Hưng	GET /api/public/clubs · GET /api/public/clubs/{slug} · POST /api/admin/clubs {name, slug?, description?, logoUrl?}	Chỉ trả thông tin công khai CLB (seed sẵn 2 CLB). Đã chốt: SYSTEM_ADMIN tạo CLB (403 SYSTEM_ADMIN_REQUIRED với người khác); slug bỏ trống thì tự tạo từ tên ("CLB Lập trình" → clb-lap-trinh), chỉ gồm a-z, 0-9, dấu gạch ngang, tối đa 80 ký tự; trùng slug → 409 CLUB_SLUG_TAKEN; trả 201 PublicClubResponse
T3, T5	Hưng	POST /api/auth/login {username, password} · POST /api/auth/google {idToken} · GET /api/me · POST /api/dev/login {email} (chỉ Dev)	Cập nhật 2026-12-04 (Thiên Ý quyết định): nhân sự đăng nhập bằng 5 tài khoản cấp sẵn (admin, quanly, bantuyen, phongvan1, phongvan2; tạo lúc khởi động khi Seed__StaffAccounts=true, mật khẩu từ env: Seed__StaffPasswords__admin riêng cho admin, Seed__StaffPassword dùng chung cho 4 tài khoản còn lại; không nằm trong migration). Sai tên/mật khẩu → 401 INVALID_CREDENTIALS (không lộ tài khoản nào tồn tại); 5 lần sai liên tiếp → 423 ACCOUNT_LOCKED 5 phút; quyền đã thu hồi → 403 PERMISSION_REVOKED. Web không còn dùng nút Google; POST /api/auth/google vẫn giữ (503 nếu không cấu hình). GET /api/me trả {id, email, name, isSystemAdmin, clubs:[{clubId, name, roles}]}
T4	Duy	POST /api/admin/clubs/{clubId}/managers {email} · GET /api/clubs/{clubId}/staff · POST /api/clubs/{clubId}/staff {email, role} · POST /api/staff-permissions/{id}/revoke	SYSTEM_ADMIN cấp CLUB_MANAGER; CLUB_MANAGER cấp/thu hồi RECRUITER, INTERVIEWER trong CLB mình
T6	Duy	GET/POST /api/clubs/{clubId}/campaigns · GET/PUT /api/campaigns/{id} · POST /api/campaigns/{id}/publish, /close, /cancel	Tự tạo 2 vòng SCREENING, INTERVIEW; check OpenAt < CloseAt; nháp ẩn khỏi public; PUBLISHED/CLOSED chỉ sửa title/description (openAt/closeAt được bỏ trống hoặc gửi lại y nguyên, lệch < 1 ms coi như không đổi, khác thì 409 CAMPAIGN_SCHEDULE_LOCKED)
T7	Duy	GET /api/public/campaigns?clubId= · GET /api/public/campaigns/{id}	Không trả Gmail nhân sự, hồ sơ, đánh giá hay ghi chú nội bộ
T8	Hưng	POST /api/public/campaigns/{id}/applications · GET /api/campaigns/{id}/applications · GET /api/applications/{id}	Đúng 7 trường + checkbox (ConsentVersion, ConsentedAt); chặn trùng MSSV/campaign & ngoài hạn; Email #1: xác nhận nộp + link tra cứu; sau T13, INTERVIEWER chỉ xem hồ sơ ca được giao (có booking ACTIVE trong ca có phân công ACTIVE của mình, quyền còn ACTIVE; ngoài phạm vi trả 403 APPLICATION_FORBIDDEN; INTERVIEWER không thấy ghi chú nội bộ). GET danh sách hỗ trợ ?search= theo tên/MSSV/email
T9	Hưng	GET /api/public/my-application (Header X-Access-Token)	Chỉ trả trạng thái ứng viên được xem; tuyệt đối không trả điểm, nhận xét hay ghi chú nội bộ
T10	Duy	PUT /api/applications/{id}/screening-result {decision, note}	Lưu nội bộ PENDING / PASS / FAIL vào RoundResult (RoundType = SCREENING), chưa công bố
T11	Duy	POST /api/campaigns/{id}/screening/publish {bookingDeadline}	Công bố V1, tạo InterviewInvitation cho PASS; Email #2 & #3: gửi mail mời chọn ca cho PASS, mail thông báo cho FAIL; lỗi mail không mất quyết định
T12	Duy	GET/POST /api/campaigns/{id}/slots · PUT /api/slots/{id} · POST /api/slots/{id}/cancel	Check StartTime < EndTime, Capacity > 0; hỗ trợ hình thức, địa điểm hoặc link Meet nhập tay; hủy mềm không xóa cứng
T13	Duy	POST /api/slots/{id}/assignments {permissionId} · POST /api/assignments/{id}/cancel · GET /api/me/schedule	Chỉ gán user có quyền INTERVIEWER cùng CLB; trả 409 INTERVIEWER_TIME_CONFLICT nếu trùng giờ (bỏ qua phân công đã hủy, ca đã hủy, đợt tuyển đã hủy và quyền đã thu hồi); GET /api/slots/{id}/assignments cho CLUB_MANAGER/RECRUITER
T14	Hưng	GET /api/public/my-application/slots · POST /api/public/my-application/booking {slotId, idempotencyKey}	Check token, PASS đã công bố, hạn booking, 1 booking ACTIVE/hồ sơ; khóa dòng DB trả 409 SLOT_FULL nếu hết chỗ; Email #4: xác nhận đặt ca. Mã lỗi: 403 NOT_INVITED, 409 BOOKING_DEADLINE_PASSED / SLOT_UNAVAILABLE / ALREADY_BOOKED / IDEMPOTENCY_KEY_REUSED, 404 SLOT_NOT_FOUND; gửi lại cùng idempotencyKey trả lại kết quả cũ (replayed = true). GET /api/public/my-application trả thêm bookingDeadline, booking và status INTERVIEW_BOOKED. PUT /api/slots/{id} trả 409 SLOT_CAPACITY_BELOW_BOOKINGS nếu capacity < số booking ACTIVE; hủy ca (T12) hủy luôn booking của ca, ghi BookingHistory CANCELLED, ứng viên được đặt lại
T15	Hưng	POST /api/public/my-application/booking/change {newSlotId, idempotencyKey} · GET /api/applications/{id}/booking-history	Check ca mới trước, đổi trong transaction (lỗi giữ nguyên ca cũ); lưu BookingHistory (ca cũ, ca mới, thời gian, tác nhân); chống gửi lặp; Email #4: xác nhận đổi ca. Mã lỗi: 409 NO_ACTIVE_BOOKING / SAME_SLOT / SLOT_FULL; booking-history: CLUB_MANAGER, RECRUITER, INTERVIEWER của ca (actor = APPLICANT hoặc Gmail nhân sự)
T16	Hưng	GET/POST/PUT /api/campaigns/{id}/criteria · POST /api/applications/{id}/evaluations · PUT /api/evaluations/{id} · POST /api/evaluations/{id}/submit	Ban tuyển cấu hình tiêu chí (min/max); Interviewer chấm DRAFT/SUBMITTED; chặn điểm ngoài khoảng; 403 nếu sửa phiếu của người khác. Đã chốt: sửa 1 tiêu chí qua PUT /api/campaigns/{id}/criteria/{criterionId} (đổi thang điểm khi đã có điểm → 409 CRITERION_IN_USE, tắt bằng isActive=false); body phiếu {comment, scores:[{criterionId, score, comment}]}, điểm gửi lên được ghi đè, điểm không gửi giữ nguyên; mỗi interviewer 1 phiếu/hồ sơ (409 EVALUATION_EXISTS); chỉ tác giả còn được phân công ca của ứng viên mới sửa/gửi (403 EVALUATION_FORBIDDEN); gửi khi thiếu tiêu chí → 409 EVALUATION_INCOMPLETE; đã gửi → 409 EVALUATION_SUBMITTED; sau khi công bố V2 → 409 INTERVIEW_ALREADY_PUBLISHED
T17	Hưng	GET /api/applications/{id}/evaluations · GET/POST/DELETE /api/campaigns/{id}/evaluation-viewers (nếu dùng bảng cấp quyền xem cho RECRUITER)	Ứng viên cấm truy cập; INTERVIEWER chỉ xem phiếu được phép; RECRUITER chỉ xem trong phạm vi được cấp quyền; áp dụng đồng nhất cho mọi API xem/xuất. Đã chốt: thu hồi bằng DELETE /api/campaigns/{id}/evaluation-viewers/{grantId} (thu hồi mềm); POST nhận {permissionId} của quyền RECRUITER đang ACTIVE; người khác tác giả chỉ thấy phiếu SUBMITTED; RECRUITER không có quyền xem → 403 EVALUATION_FORBIDDEN
T18	Hưng	GET /api/campaigns/{id}/interview-summary · PUT /api/applications/{id}/interview-result {decision, reason} · POST /api/campaigns/{id}/interview/publish · GET /api/applications/{id}/result-history	Tổng hợp từ phiếu được phép xem (không tự động quyết định theo điểm); sửa sau công bố chỉ CLUB_MANAGER + bắt buộc reason + lưu RoundResultHistory; Email #5: kết quả cuối. Đã chốt: trước công bố CLUB_MANAGER/RECRUITER lưu {decision, note}; chỉ hồ sơ đã được mời (409 NOT_IN_INTERVIEW_ROUND); công bố khi còn người được mời chưa có PASS/FAIL → 409 INTERVIEW_INCOMPLETE; sửa sau công bố của người không phải CLUB_MANAGER → 403 RESULT_CHANGE_FORBIDDEN và gửi lại email #5 cập nhật; summary chỉ dùng phiếu SUBMITTED, cần quyền đọc phiếu T17
T19	Duy	GET /api/clubs/{clubId}/email-deliveries · POST /api/email-deliveries/{id}/retry	Theo dõi đủ 5 loại email; retry theo IdempotencyKey không gửi trùng; lỗi email không rollback nghiệp vụ; gửi thật qua Resend khi có Email__Resend__ApiKey (header Idempotency-Key), không có key thì chỉ ghi log
T20 (điều kiện)	Hưng/Duy	GET/PUT /api/clubs/{clubId}/calendar-settings · GET /api/clubs/{clubId}/calendar-syncs · POST /api/calendar-syncs/{id}/retry	Chỉ làm sau T14–T15 và T19; đồng bộ tạo/cập nhật/hủy sự kiện + Meet tự động hoặc link thủ công; lỗi Google không làm mất booking
T21	Duy	GET /api/campaigns/{id}/stats	Tính trực tiếp không tạo bảng snapshot; trả đủ tổng hồ sơ, PASS/FAIL V1, được mời, đã đặt lịch, PASS/FAIL V2, tỷ lệ kèm tử số/mẫu số ("Chưa có dữ liệu" khi mẫu số = 0; ghi rõ chưa triển khai điểm danh nên không có chỉ số tham gia/vắng). Đã chốt: CLUB_MANAGER/RECRUITER; rates[] gồm key, label, numerator, denominator, percent, display
6. Quy ước Git, PR, Migration & AI Log
Mỗi PR tương ứng 1 task SRS (hoặc cặp task liền kề), squash merge vào main sau khi CI xanh và có ít nhất 1 thành viên khác approve.

Đặt tên nhánh:

Nền tảng: chore/p0-foundation

Backend: feat/<hung|duy>-t<NN>-<chu-de> (PR tách schema thêm hậu tố -schema, ví dụ feat/hung-t08-schema).

Frontend: feat/y-fe-<man-hinh> (ví dụ feat/y-fe-apply-form).

Mô tả PR bắt buộc có 5 mục kiểm tra theo SRS: (1) Task đã hoàn thành, (2) File chính thêm/sửa, (3) Bảng và migration đã tạo + lý do, (4) Cấu hình/credential còn thiếu, (5) Cách test qua Swagger/UI.

Review SLA: PR của Hưng do Duy hoặc Thiên Ý review; PR của Duy do Hưng review logic trong vòng 30 phút. Mọi PR nhạy cảm về bảo mật/concurrency (T4, T5, T8, T9, T14–T18) bắt buộc Thiên Ý chạy test thật qua Swagger trước khi merge.

Quy trình Migration chống conflict:

Chỉ tạo migration sau khi rebase lên main mới nhất; đặt tên theo gợi ý SRS (AddClubs, AddRecruitmentCampaigns, AddClubUserPermissions, AddApplications, AddApplicationAccessTokens, AddRoundResults, AddInterviewInvitations, AddInterviewSlots, AddInterviewAssignments, AddInterviewBookings, AddBookingHistory, AddInterviewEvaluations, AddEvaluationViewPermissions, AddEmailDeliveries).

Đọc toàn bộ file migration vừa sinh để chắc chắn không chứa bảng/cột ngoài phạm vi.

Nếu AppDbContextModelSnapshot.cs xung đột: xóa migration trên nhánh local, rebase main, chạy lại dotnet ef migrations add. Tuyệt đối không sửa tay file snapshot.

Merge các PR có migration lần lượt từng cái một; ai merge xong nhắn ngay vào nhóm để người kia rebase.

Không bao giờ xóa hoặc sửa migration đã chạy lên Neon; cần đổi schema thì tạo migration sửa tiếp theo.

AI Log: Mỗi PR kèm file docs/ai-logs/YYYY-MM-DD-<ten>-t<NN>-<chu-de>.md theo TEMPLATE.md để pass CI.

7. Tiêu chí nghiệm thu từng mốc (M0–M4) & Bàn giao cuối
Một mốc chỉ tính là hoàn thành khi toàn bộ PR đã merge vào main và Thiên Ý xác nhận chạy đạt trên Swagger/Deploy.

M0 (H2) — Nền tảng chạy được

[ ] dotnet run khởi động ổn định, /health và Swagger hoạt động với PostgreSQL local.

[ ] Có 2 migration riêng biệt AddClubs và AddRecruitmentCampaigns, không chứa dữ liệu seed; seed lúc chạy tạo 2 CLB + 1 đợt mở ở Development.

[ ] POST /api/dev/login chỉ hoạt động ở Development; lỗi API trả đúng format { code, message, details }.

[ ] CI chạy build + test + check AI log; AGENTS.md mới đã merge; khung BE chạy trên Render + Neon.

M1 (H5) — Xác thực Google, Phân quyền & Ca phỏng vấn

[ ] Gmail chưa cấp quyền bị từ chối; Gmail đã cấp nhận JWT; thu hồi quyền chặn ngay request kế tiếp.

[ ] SYSTEM_ADMIN cấp CLUB_MANAGER; CLUB_MANAGER cấp/thu hồi RECRUITER, INTERVIEWER đúng phạm vi CLB.

[ ] Tạo, sửa, hủy mềm ca phỏng vấn; chặn StartTime >= EndTime và Capacity <= 0.

M2 (H9) — Hồ sơ, Vòng 1, Phân công & Chọn ca

[ ] Nộp hồ sơ chặn thiếu 7 trường, chưa tick checkbox, trùng MSSV trong đợt, ngoài hạn; lưu ConsentVersion + ConsentedAt; gửi email xác nhận có link /status#t=<token>.

[ ] Token chỉ lưu hash, không xuất hiện trong log server; không cho tra cứu bằng MSSV.

[ ] Chấm & công bố V1 gửi đúng email cho nhóm PASS (mời chọn ca) và FAIL; lỗi email không làm mất kết quả.

[ ] Phân công INTERVIEWER chặn trùng giờ; GET /api/me/schedule trả đúng lịch được giao.

[ ] Gửi 2 request đồng thời vào ca chỉ còn 1 chỗ: đúng 1 request thành công, request còn lại nhận 409 SLOT_FULL.

M3 (H13) — Backend hoàn chỉnh

[ ] Đổi ca lỗi giữ nguyên ca cũ; bấm lặp cùng idempotencyKey không tạo 2 booking ACTIVE; lưu đủ BookingHistory và gửi email xác nhận đổi ca.

[ ] INTERVIEWER gọi API T8 chỉ thấy hồ sơ thuộc ca mình được giao; không sửa được phiếu của người phỏng vấn khác.

[ ] RECRUITER chỉ xem phiếu nhận xét và bảng tổng hợp V2 trong phạm vi được phân quyền; link tra cứu ứng viên không bao giờ lộ điểm hay ghi chú.

[ ] Công bố V2 gửi email kết quả cuối; sửa sau công bố chỉ CLUB_MANAGER được làm, bắt buộc lý do và lưu RoundResultHistory.

[ ] EmailDelivery theo dõi đủ 5 loại email và retry không gửi trùng.

[ ] API T6, T7 và T21 chạy chuẩn trên Render + Neon; mẫu số 0 trả "Chưa có dữ liệu".

M4 (H22) — Frontend & E2E hoàn chỉnh

[ ] Luồng public & ứng viên: xem CLB/đợt tuyển, nộp hồ sơ, tra cứu bằng link fragment, chọn & đổi ca.

[ ] Luồng nhân sự đủ 4 vai trò: SYSTEM_ADMIN, CLUB_MANAGER, RECRUITER, INTERVIEWER, kèm màn hình theo dõi/retry Email và Dashboard thống kê.

[ ] Bản Vercel đăng nhập Google thật và chạy thông suốt kịch bản demo H23.

Checklist tài liệu bàn giao cuối dự án (theo yêu cầu # KẾT THÚC của SRS):

[ ] Tóm tắt toàn bộ module Backend đã triển khai.

[ ] Danh sách đầy đủ các migrations theo đúng thứ tự thời gian và bảng chịu tác động.

[ ] Hướng dẫn cấu hình PostgreSQL (local + Neon) và Google Workspace/OAuth + dịch vụ Email.

[ ] Danh sách rõ ràng những phần Google cần credential/quyền của quản trị Workspace (OAuth Production verification, Calendar/Meet nếu chưa cấp).

[ ] Liệt kê các nghiệp vụ chưa triển khai (ví dụ điểm danh phỏng vấn, hoặc T20 Calendar/Meet nếu không làm) kèm lý do cụ thể.

[ ] Lệnh khởi chạy dự án local (BE + FE) và quy trình chạy migration thủ công.

8. Rủi ro, phương án xử lý & 3 việc cần chốt trước H0
3 quyết định bắt buộc chốt trước H0:

[ ] Chọn tổng lịch 24 giờ (FE bắt đầu ở M3) hay rút gọn ~20 giờ (FE bắt đầu luồng public/ứng viên ngay từ M2 ở H9).

[ ] Chọn dịch vụ gửi email HTTP (Brevo, Resend hoặc Gmail API gmail.send) và xác định địa chỉ hộp thư chung của CLB.

[ ] Xác nhận gắn tag v1-demo cho main hiện tại và xóa code cũ khi merge P0.

Rủi ro	Mức ảnh hưởng	Phương án xử lý chủ động
Hưng quá tải đường găng (~14 giờ)	Trễ mốc M3, đẩy lùi FE	Chuyển T18 sang Duy ngay khi Duy xong T21; Thiên Ý phụ trách cấu hình env/OAuth; tạm gác T20 dùng link Meet thủ công
Duy trễ PR schema (T4, T12, T11, T13)	Chặn T5, T14, T16–T17 của Hưng	Áp dụng nghiêm quy tắc Schema trước/API sau và cơ chế Hưng nhận tiếp sau quá hạn 30 phút
FE phát hiện thiếu field ở Giai đoạn B	Tốn thời gian sửa qua lại	Thiên Ý kiểm tra response thật trên Swagger ở từng mốc M0–M3; cả Hưng và Duy trực sửa nóng trong Giai đoạn B
Google OAuth ở chế độ Testing	Tài khoản ngoài danh sách không login được	Thiên Ý thêm sẵn toàn bộ Gmail nhóm, tài khoản demo và Gmail giảng viên/người chấm vào Test Users từ H0
Render gói free bị ngủ (cold start)	Lần gọi đầu khi demo bị chậm	Gọi GET /health trước buổi demo 5–10 phút
Xung đột ModelSnapshot của EF Core	Hỏng lịch sử migration	Không sửa tay snapshot; luôn xóa migration local, rebase main và chạy lại dotnet ef migrations add