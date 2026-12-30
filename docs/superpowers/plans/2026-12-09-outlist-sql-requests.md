# Outlist SQL Requests Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Đưa yêu cầu QIP_Chemical_outlist vào danh sách Cân thêm, gộp đúng định mức, nhận khóa khi scan, lưu/trả khóa an toàn và giữ luồng Inlist.

**Architecture:** Tách điều phối Outlist mới khỏi ExtraWeighing legacy, dùng nhóm SQL liên kết nhiều yêu cầu và snapshot định mức từng mẻ. Thực cân tiếp tục ghi một lần trong Weigh_Chemical qua context Outlist tùy chọn của transaction lưu hiện có; Inlist/MERGE dùng context=NULL. UI hiện tại dùng chung bộ scan/giới hạn/ổn định/chia tua/mẻ đã kiểm chứng.

**Tech Stack:** C# WinForms/DevExpress 23.2, .NET Framework 4.8.1 x64, System.Data.SqlClient, SQL Server LVL 10.0.1600.22, SQLite cho tua cân tạm; LocalDB cô lập cho ghi thử.

**Spec:** [2026-12-09-outlist-sql-requests-design.md](../specs/2026-12-09-outlist-sql-requests-design.md). Đọc cả hai tài liệu; đây là bản dự thảo chờ duyệt, không phải lệnh thực thi.

## Global Constraints

- Nguồn đăng ký là `dbo.QIP_Chemical_outlist`; định mức lấy trực tiếp `ChemicalQty`, không tính lại `Standard*Qty`.
- Chỉ gộp cùng ngày/xưởng/giờ/hợp chất; mỗi ID nguồn được nhận đúng một lần đang có hiệu lực.
- Chỉ khóa sau scan đúng đơn chất đầu tiên và trước arm cân; không khóa lúc đọc, chọn dòng, scan thùng hoặc scan sai.
- Yes/No chỉ trước khi bắt đầu cân; không thêm yêu cầu sau arm, tua tạm hoặc bất kỳ actual SQL nào.
- IsLock là khóa chỉnh sửa, không phải cờ hoàn tất; Complete phải đủ mọi đơn chất/mọi mẻ đã commit.
- LVL `SplitBatchNo`, nơi khác `BatchNo`, alias giao diện `BatchNo`. `Is_Extra`: 0/NULL Inlist, 1 Outlist, 2 MERGE; GroupID mới NULL cho dữ liệu cũ.
- Cân thêm không gộp giờ. Giữ me-15 bù thiếu/sai số từng tua; me-n mỗi mẻ cân thật; gram1/kg3; ổn định1s rồi countdown cấu hình, dao động không quá1g.
- Không đưa ERP vào transaction ghi LVL. Kết nối mới LVL phải giữ quy tắc Read Committed của OpenConnect; không hạ Serializable của transaction ghi.
- Giữ outcome chưa ghi/rejected/unknown/committed-refresh-failed, receipt/tua tạm và remark code/operation/build. Không retry INSERT khi chỉ lỗi refresh.
- Chưa sửa CSDL vận hành/code/version/commit/push/run app trong nhiệm vụ lập kế hoạch. Khi thực thi cần backup và chấp thuận SQL; không kill phiên cân.
- Những đề xuất tại mục cuối Spec phải được duyệt trước Task1. Không coi viết kế hoạch là phê duyệt thay đổi tính năng cũ.

## Review Focus

1. Hai máy nhận cùng ID hoặc mất phản hồi claim: chỉ một nhóm có hiệu lực; retry xác minh ClaimToken, không nhân nhóm (Task2).
2. Đăng ký sửa/xóa/thêm trong lúc dialog mở hoặc giữa kiểm tra và khóa: tổng/ID khớp lựa chọn Yes/No; không giữ transaction qua dialog (Task2/3).
3. Một nhóm gồm nhiều request, nhiều đơn chất/mẻ: lưu actual một lần; không nhân số cân qua join nguồn; Partial không mở khóa nguồn (Task4/5).
4. SQL đã commit nhưng mạng/refresh lỗi, Hủy hoặc callback tới muộn: không insert lại/nhả khóa nhầm/ghi đè scope mới (Task4/5/6).
5. Lượt legacy, cấu hình chia/tỷ lệ thay đổi, app crash và SQL2008 pool giữ Serializable: giữ lịch sử/tua tạm, resume đúng snapshot, không tự takeover hoặc hạ transaction (Task1/4/7).

## Cấu trúc file và giao diện giữa các task

**Bản xem nhanh cho người duyệt:** tải yêu cầu SQL → cộng các yêu cầu chưa nhận cùng giờ/hợp chất → quét thùng → scan đúng đơn chất đầu tiên → hỏi Yes/No nếu có dòng mới → nhận khóa đủ các ID → cân/lưu như cũ. Hủy trước thực cân thì trả khóa; cân dở giữ khóa; đủ mọi đơn chất/mẻ thì xanh. Tài liệu Spec giải thích các đề xuất cần bổ sung trước khi bắt đầu; chưa có SQL hay code sản phẩm nào được thực hiện.

Giữ `Cls/ExtraWeighing.cs`, `Database/DataLocal.cs:ExtraWeighPlan` cho legacy. Không tách lại toàn bộ form lớn hoặc tạo bộ công thức cân thứ hai.

| File dự kiến | Trách nhiệm |
|---|---|
| `Cls/OutlistSqlModels.cs` | DTO, định danh scope/group, snapshot, kết quả claim/release. |
| `Cls/OutlistSqlRepository.cs` | Đọc nguồn/ngày, badge, actual theo nhóm bằng kết nối riêng. |
| `Cls/OutlistGroupStore.cs` | Transaction claim/release, xác minh chủ nhóm, hoàn tất trong transaction caller. |
| `Cls/OutlistSqlWeighing.cs` | Dựng grid/công thức/mẻ từ nguồn hoặc nhóm đã đóng băng, không viết actual. |
| `Frm/Weigh_Chemical.Outlist.cs` | Mode, chọn nguồn legacy/SQL, tải Outlist và thay đường nhập định mức khi SqlRequests. |
| `Frm/Weigh_Chemical.OutlistSql.cs` | Dialog Yes/No, nhận nhóm, readiness, badge/timer và scope callbacks. |
| `Cls/ClsExecuteSQL.cs`, `.Outlist.cs`, `.Saved.cs` | Hook context vào scan/detail/lưu/xác nhận; nhánh NULL giữ luồng cũ. |
| `Frm/Weigh_Chemical.cs`, `.SaveFlow.cs` | Điểm nối scan đầu, lưu, hủy; receipt gồm GroupID/token. |
| `Database/Migrations/20261209_OutlistSqlGroups*.sql` | Preflight, migration thủ công, rollback bảo toàn dữ liệu. |
| `Tests/Run-OutlistSqlTests.ps1`, `Tests/Infrastructure/PrepareOutlistSqlIsolation.py` | Runner lưu trong Git, build riêng và chặn mọi SQL ngoài LocalDB/fixture. |

Các kiểu chung (tên và hợp đồng phải thống nhất khi thực hiện):

- `OutlistScope`: SiteFactory(string), Date(DateTime.Date), Workshop(string); `OutlistKey`: Scope + ReportTime(string) + ChemicalID(string).
- `OutlistRequestSnapshot`: ID(int), ReportID(int), Key, ChemicalQty(decimal), Qty/Standard, Line/RY/Article. Snapshot so cả dữ liệu nguồn và context liên quan khi claim.
- `OutlistPreview`: Key, Requests(OutlistRequestSnapshot[]), TargetKg(decimal), Recipe(DataTable), ExpandedBatches(DataTable), Signature(string). ID/qty immutable sau khi chốt.
- `OutlistClaim`: GroupID(long), ClaimToken(Guid), Key, SourceIDs(int[]), TargetKg(decimal), Batches(DataTable), OwnerUser/Machine/Box(string).
- `OutlistSaveContext`: GroupID(long), ClaimToken(Guid), User/Machine/Box(string), BatchNo(int). Context được chụp vào receipt, không đọc lại từ selection sau await.
- `OutlistClaimResult`: Kind enum(Claimed,AlreadyClaimedByToken,SnapshotChanged,LockedByOther), Claim nullable, MessageCode(string).
- `OutlistReleaseResult`: Kind enum(Released,RetainedPartial,RetainedUncertain,NotOwner), MessageCode(string).
- `OutlistBadge`: PendingGroups(int), LastSuccess(DateTime), IsStale(bool), InvalidRequests(int).

## Task 1: Contract SQL, snapshot và fixture kiểm thử

**Files:** Create migration `20261209_OutlistSqlGroups_Preflight.sql`, `20261209_OutlistSqlGroups.sql`, `20261209_OutlistSqlGroups_Rollback.sql`; create `Cls/OutlistSqlModels.cs`, `Tests/OutlistSqlSchemaTests.cs`, runner/infrastructure nêu trên; modify csproj chỉ thêm Compile/Content cần thiết.

**Interfaces:** Produces DTO chung; SQL Group/GroupItem/GroupBatch và nullable Weigh_Chemical.OutlistGroupID theo Spec. Runner nhận `-Suite Schema|Claim|Scan|Save|Cancel|Badge|Regression|All` và `-ArtifactsRoot <workspace path>`.

- [ ] Step1: Tạo backup branch tại HEAD thực tế và sao lưu working tree/bộ app đủ DLL/config vào artifacts; ghi manifest SHA/build/version. Không commit hộ thay đổi sẵn có. Thực hiện sau khi người dùng duyệt triển khai, dùng manage-git/Manage/careful-coding.
- [ ] Step2: Viết Schema tests đỏ: migration chạy2lần giữ ID/weight/NULL marker; source hai ID có ChemicalQty bằng nhau vẫn là hai yêu cầu; null ReportID/orphan/qty<=0 có lỗi rõ; NULL IsLock hiểu chưa khóa nhưng dữ liệu mới có default0 nếu migration được duyệt; snapshot XML giữ0.0004kg và nhiều mẻ.
- [ ] Step3: Tạo runner build output riêng; adapter chỉ cho `(localdb)` và DB prefix `CodexOutlistSql_`, từ chối production trước bất kỳ query. SQL write tests tự tạo/xóa DB/SQLite riêng trong ArtifactsRoot. Compile tests bằng VS Roslyn, dùng cấu hình .NET4.8.1/x64 thực tế; không cần test framework mới. Chạy `& .\Tests\Run-OutlistSqlTests.ps1 -Suite Schema -ArtifactsRoot ..\artifacts\outlist-sql-20261209`; xác nhận FAIL ở contract chưa có.
- [ ] Step4: Viết preflight chỉ SELECT sys.columns/indexes/FK và đếm dữ liệu không hợp lệ, xác minh schema từ ảnh, đơn vị kg, ID duy nhất và ReportID join. So SQL2008 compatibility100; không dùng JSON/THROW/CREATE OR ALTER/STRING_AGG. Không đổi rộng cột hoặc thêm PK/FK nếu kiểm tra dữ liệu không đạt.
- [ ] Step5: Viết migration thêm bảng/index/column theo Spec bằng transaction, không đổi dữ liệu cũ. Group state lưu tinyint 0=Locked,1=Partial,2=Complete,3=Cancelled; ClaimToken unique; GroupItem Active=1 gồm cả Complete, Active=0 chỉ Cancelled. GroupBatch định mức chốt; XML schemaVersion=1. Rollback schema phải từ chối nếu đã có nhóm/actual/tua liên quan; rollback vận hành dùng flag/binary tương thích, không DROP để ép quay lui.
- [ ] Step6: Chạy Suite Schema → PASS, diff dữ liệu trước/sau bằng ID/schema/value/duplicate; review SQL thủ công trước gửi người dùng chạy. Commit gợi ý khi được phép: `feat(outlist): define SQL request groups and safe schema contract`.

## Task 2: Tải nguồn, gộp và nhận khóa nguyên tử

**Files:** Create `Cls/OutlistSqlRepository.cs`, `Cls/OutlistGroupStore.cs`, `Tests/OutlistSqlClaimTests.cs`; modify csproj.

**Interfaces:**
- Repository: `Task<DataTable> ReadRequestsAsync(OutlistScope scope)`, `Task<DataTable> ReadGroupActualsAsync(long groupId,int? batchNo)`, `Task<OutlistBadge> CountPendingAsync(OutlistScope scope)`.
- Store: `Task<OutlistClaimResult> ClaimAsync(OutlistPreview chosen,Guid token,string user,string machine,string box)`, `Task<OutlistClaim> FindClaimAsync(Guid token)`.
- Kết nối riêng mỗi thao tác, own/dispose đúng phạm vi; khởi tạo read isolation bằng quy tắc hiện có. Không dùng ClsExecuteSQL.con chung cho task nền.

- [ ] Step1: Viết test đỏ `TwoRequestsSumOnce`:2+3=5, distinctID giữ2; `SameAmountNotDistinctSum`:2+2=4; khác giờ/xưởng/ngày không cộng; request đã có group Complete không quay về pending; nguồn IsLock1 thiếu group báo LOCK-ORPHAN.
- [ ] Step2: Viết test đỏ `TwoClaimersOneWinner`: cùng2ID có đúng1 nhóm có hiệu lực; `ClaimAtomicFailure` lỗi update dòng2 rollback khóa/header/items/batches; `ClaimTokenLostReply` xác minh lại ra đúng nhóm ban đầu.
- [ ] Step3: Viết test đỏ đăng ký UPDATE/DELETE có WHERE IsLock=0 chạy cạnh tranh claim: hoặc sửa thắng và claim báo snapshot changed, hoặc claim thắng và sửa ảnh hưởng0dòng. Thêm/xóa/sửa lúc dialog mở không nhận âm thầm; No chỉ khóa IDs cũ, Yes chỉ khóa IDs được hỏi.
- [ ] Step4: Run Suite Claim → FAIL; triển khai query nguồn một lần, group ở scope đầy đủ; ID không hợp lệ có diagnostics, không tự bỏ để làm số chờ=0. Badge chỉ đọc local SQL, không ERP.
- [ ] Step5: Triển khai ClaimAsync transaction ngắn theo Spec, khóa IDs theo thứ tự, cấp batch từ MAX cả actual cũ và reservation GroupBatch cùng scope. Giữ ClaimToken để xử lý unknown, commit xong mới return Claimed; không tự retry mutation khi mất phản hồi.
- [ ] Step6: Run Suite Claim → PASS; xác minh không mở khóa/ghi trùng khi SQL timeout/deadlock/mất phản hồi giả lập. Commit gợi ý: `feat(outlist): aggregate requests and claim all source rows atomically`.

## Task 3: Preview, grid và Yes/No đúng thời điểm

**Files:** Create `Cls/OutlistSqlWeighing.cs`, `Frm/Weigh_Chemical.OutlistSql.cs`, `Tests/OutlistSqlScanUiTests.cs`; modify `Frm/Weigh_Chemical.Outlist.cs`, main form scan/load/DS2/DS3 routing, `App.config` (chỉ feature flag), csproj.

**Interfaces:**
- Service: `Task<DataTable> LoadDayAsync(OutlistScope scope)`, `Task<OutlistPreview> PreparePreviewAsync(OutlistKey key,int[] sourceIds)`, `Task<OutlistRequestSnapshot[]> FindNewRequestsAsync(OutlistPreview displayed)`, `Task<DataTable> DetailsAsync(OutlistClaim claim,int batchNo)`, `Task<DataTable> LinesAsync(int[] sourceIds)`.
- Form: `Task<bool> PrepareSqlOutlistScanAsync(DataRow matchedComponent)`; `OutlistClaim _outlistClaim`; `OutlistSource=LegacyLocal|SqlRequests`. Chỉ task này tạo Yes/No, không trong repository.

- [ ] Step1: Viết test đỏ grid1 tổng ChemicalQty, grid2 đúng ReportID/Line/RY/Qty/Standard; recipe lấy nguồn ERP hiện hành LVL và route cũ nơi khác. Định mức nhỏ0.0004kg hiển thị0.4g, không bị round trước đổi đơn vị; No tăng dần.
- [ ] Step2: Viết test đỏ `BoxOnlyDoesNotLock`, `WrongComponentDoesNotLock`, `NewRequestYes5Plus1Equals6`, `NoKeeps5New1Unlocked`; xác nhận Yes/No gọi sau match đơn chất nhưng trước arm/MinMax, không giữ transaction trong lúc dialog.
- [ ] Step3: Viết test đỏ `NoPromptAfterArmedOrPartialOrCommit`, `TwoRapidScansOneClaim`, `CancelDialogNoClaim`, `StaleDetailCannotArm`. Cả scan theo mã/tên/mapping và standalone100% có cùng chính sách. Khi Qty thay đổi sau Yes phải dựng lại details/tolerance/key trước arm, không dùng cached5kg cho6kg.
- [ ] Step4: Run Suite Scan → FAIL. Triển khai SqlRequests branch thay scan-tạo/nhập kg bằng chọn request preview; giữ LegacyLocal để tiếp tục lượt cũ, không tự tạo yêu cầu SQL từ scan lạ. Dùng cùng me-n expansion/me-15 core và lưu GroupBatch snapshot; sửa routing tối thiểu, không nhân bản công thức.
- [ ] Step5: Outlist cả ngày/xưởng có cột Khung giờ theo đề xuất cần duyệt; selection lấy context từ dòng. Lịch sử nhóm Complete riêng, yêu cầu mới cùng chất hiện nhóm pending riêng. Preview chưa claim không giả GroupID; định danh ổn định bằng scope+sortedSourceIDs. Sau claim bind/focus bằng GroupID+BatchNo, không chỉ ChemicalID. Chặn đổi mode/scope khi đang xử lý/cân dở như cũ.
- [ ] Step6: Run Suite Scan → PASS, xác nhận không giữ IsLock sau lỗi chuẩn bị trước nhận cân; sau claim nếu lỗi UI phải xử lý hủy/xác minh theo Task5, không nhả tùy tiện. Commit gợi ý: `feat(outlist): load SQL plans and confirm additions before first weighing`.

## Task 4: Lưu actual một lần và hoàn tất đúng nhóm

**Files:** Modify `Cls/ClsExecuteSQL.cs:_Insert_Can`, `Cls/ClsExecuteSQL.Outlist.cs`, `Cls/ClsExecuteSQL.Saved.cs`, `Cls/OutlistGroupStore.cs`, `Frm/Weigh_Chemical.cs:SaveWeighingAsync`, `.SaveFlow.cs`; create `Tests/OutlistSqlSaveTests.cs`.

**Interfaces:**
- Thêm optional parameter cuối `OutlistSaveContext outlistContext=null` vào `_Insert_Can`, giữ kiểu trả Task<bool> và tham số cũ. Trong transaction gọi `Task VerifyOwnerAsync(SqlConnection c,SqlTransaction tx,OutlistSaveContext context)` và `Task RefreshCompletionAsync(SqlConnection c,SqlTransaction tx,long groupId)` của Store.
- `ClsExecuteSQL.OutlistGroupID` kiểu `long?` cho reads detail/scan; `ReadSavedActualsAsync(...,long? outlistGroupId=null)` thêm tham số cuối. Nhánh SqlRequests yêu cầu có GroupID đã xác nhận trước save, không fallback qua query legacy.
- CommittedSave receipt thêm GroupID/token; dùng GroupID+BatchNo để xác nhận/UI, source membership không nhân actual.

- [ ] Step1: Viết test đỏ một nhóm2request,2đơn chất → đúng2actual khi không chia mẻ, tất cả Is_Extra1 cùng GroupID; joinGroupItem không làm tổng5thành10. Cùng mã có nhóm mới không bị nhận đã cân hoặc trùng với nhóm cũ; duplicate cùngGroup/Batch/component bị chặn.
- [ ] Step2: Viết test đỏ LVL cân+InputSource+GroupState cùngcommit; ép lỗi InputSource/refreshCompletion thì rollback actual. Chất1 commit → Partial/khóa giữ; chất2 cuối mọibatchcommit → Complete/blue/khóa giữ. Thùng/người/máy/token khác không được save vào nhóm.
- [ ] Step3: Viết test đỏ me-n nhiều batch và me-15 nhiều tua: n-1 không hoàn tất cả nhóm; actual tổng tua chỉ ghi một lần; đuôi 0.4g giữ nguyên; recipe/tare đổi sau claim không chia lại nhóm. ERP validation ngoài transaction, snapshot thay đổi phải từ chối có remark, không ghi theo công thức khác.
- [ ] Step4: Run Suite Save → FAIL; thêm hook tùy context bên trong transaction hiện có, GroupID vào INSERT duy nhất, trạng thái tính từ toàn bộ component×GroupBatch; không bọc _Insert_Can đãcommit bằng transaction mới. Inlist/MERGE/contextNULL SQL/outcome không đổi ngoài scope được duyệt.
- [ ] Step5: Fast refresh actual theo đúng GroupID/BatchNo, không full reload/ERP sau mỗi chất. Test unknown giữ receipt/token; committed+refresh-failed báo ĐÃ LƯU, retry chỉ SELECT; callback nhóm A tới muộn không ghi đè nhóm B. Nhóm Complete tô xanh, Partial cam, pending đen.
- [ ] Step6: Run Suite Save → PASS và các test outcome/save-refresh liên quan. Commit gợi ý: `feat(outlist): link committed weights to groups and complete atomically`.

## Task 5: Hủy, trả khóa và phục hồi phiên

**Files:** Modify `Cls/OutlistGroupStore.cs`, form `CancelWeighingAsync`, `OutlistSqlWeighing`, `Database/DataLocal.cs` chỉ key/context của tua SQL; create `Tests/OutlistSqlCancelTests.cs`.

**Interfaces:** `Task<OutlistReleaseResult> ReleaseUnstartedAsync(long groupId,Guid token,string user,string machine,bool hasLocalPartials)`; `Task<OutlistClaim> ReadOwnedPendingAsync(OutlistScope scope,string user,string machine)` trả nhóm theo quyền/scope hoặc lỗi ambiguity, không tự chọn bừa. Key SQLite SqlRequests thêm `|OUTLISTGROUP:<GroupID>` sau context cũ, Legacy/MERGE/Inlist giữkey.

- [ ] Step1: Viết test đỏ scan → Hủy trước thực cân trả đủ hai ID về IsLock=0 và Group=Cancelled/Item.Active=0; hai ID được nhận lại lần sau có GroupID mới. Người/máy/token khác hủy không nhả. Hủy song song save: nếu actual commit trước thì giữ Partial/khóa, không trả quyền sửa. Sau Cancelled, người đăng ký có thể sửa/xóa dòng mở khóa mà không bị FK lịch sử chặn.
- [ ] Step2: Viết test đỏ chất 1 đã lưu/chất 2 chưa → giữ mọi ID nguồn IsLock=1; n-1 đã lưu/n-2 chưa → giữ; unknown save/claim → chỉ xác minh, không mở khóa. Tua SQLite tồn tại → giữ trừ khi quy trình hủy tua có xác nhận hoàn tất; không DeleteData toàn cục.
- [ ] Step3: Viết test đỏ restart cùng máy khôi phục target/recipe/batches từ SQL và partials đúng GroupID; marker1 legacy/GroupID NULL không gán bừa cho request; lock orphan/no owner không takeover. Mất phản hồi Release phải xác minh state, không nhả nhóm đã nhận lại.
- [ ] Step4: Run Suite Cancel → FAIL; thực hiện release với token + group lock + kiểm actual trong transaction; không dùng kết quả kiểm tra trước transaction để quyết định nhả. Thời gian hết hạn không tự làm IsLock=0. Không chỉnh UserID/UserDate người đăng ký khi nhận/nhả.
- [ ] Step5: Run Suite Cancel → PASS; kiểm thêm cancel/serial/callback muộn/read-onlyrefresh hiện có. Commit gợi ý: `feat(outlist): release only unstarted groups and preserve partial recovery`.

## Task 6: Badge nhẹ, thông báo và phân biệt trạng thái

**Files:** Modify form `.OutlistSql.cs`, `.Outlist.cs`, `.Designer.cs` nếu cần cột/label; repository CountPendingAsync; create `Tests/OutlistSqlBadgeTests.cs`; update `docs/diagnostics-save-load.md`.

**Interfaces:** `Task RefreshOutlistBadgeAsync(OutlistScope scope,int scopeVersion)`; timer30s gọi tác vụ dùng chung đang chạy, không tải chồng. LastSuccess/IsStale từ DTO; callbacks bỏ qua scopeVersioncũ/formđóng.

- [ ] Step1: Viết test đỏ badge: hai request cùng nhóm → 1 chờ; một Partial + một nhóm pending mới → 2 chờ; Complete không đếm; đổi ngày/xưởng không lẫn. InvalidRequests có dấu lỗi cấu hình, không báo hết việc.
- [ ] Step2: Viết test đỏ SQL badge WAITFOR 2s không chặn scan/UI; nhiều scan/timer chỉ một query badge, không full reload đang cân; timeout giữ số cũ + stale; callback ngày cũ không ghi đè ngày mới; đóng form hủy timer an toàn.
- [ ] Step3: Run Suite Badge → FAIL; triển khai badge đỏ cố định, màu dòng theo state/actual, không theo IsLock. Mọi error qua diagnostics, không ghi QR/password. Mã ổn định: `WC-OUTLIST-SCHEMA`, `-SOURCE-INVALID`, `-PLAN-CHANGED`, `-LOCKED`, `-LOCK-ORPHAN`, `-CLAIM-UNKNOWN`, `-RELEASE-RETAINED`, `-BADGE-STALE`; giữ code WC-SAVE hiện có cho outcome lưu.
- [ ] Step4: Run Suite Badge → PASS. SQL count không ERP; đo cold/warm, số dòng query và khoảng trễ UI, không tự tăng timeout để làm test qua. Commit gợi ý: `feat(outlist): show pending requests without blocking scan`.

## Task 7: Manage, nghiệm thu và đường quay lại

**Files:** Create `docs/outlist-sql-user-guide.md`, `docs/outlist-sql-rollout.md`; update runner để chạy Regression và các skill notes sau khi đã kiểm chứng (skill-creator cho file skill ngoài repo, không sửa chúng trong nhiệm vụ plan này).

**Interfaces:** `Run-OutlistSqlTests.ps1 -Suite Regression|All` chạy suite mới + suite cũ bằng đúng args từ source tests. ArtifactsRoot phải nằm workspace, không dựa vào scripts/fixtures ngoàiGit của các phiên trước.

- [ ] Step1: Chạy toàn bộ suite mới và regression bắt buộc: OutlistUi/Mode/Integration legacy; ActiveChemicalScan, SummaryNoSort, DetailWeightDisplay, WeighLimitUnit, StabilityCountdown, PartialWeighing, FactoryBatchColumn, SplitBatchInsert, MergedTime/Ui, SaveFlow/RefreshUi, FormulaSource, LatestLoadQueue, PooledReadIsolation, BoxScanConnection. Runner đọc đúng modeargs LocalDB/fixture; không chạy với binaryproduction có gettersDBhardcoded.
- [ ] Step2: Full form Application.Run: scan thùng một lần → chất chính lưu → scan/lưu chất phụ → hợp chất A đủ → thùng B → hợp chất B; SqlRequests Yes/No, scan mã/tên/mapping; SQL delay/timeout/cancel; me-15 30kg, 14.5→15.5; me-n n-1/n-2; g0.4/kg3; cùng mã hai nhóm; Inlist+MERGE giữ hành vi. Kết quả phải chỉ rõ giả lập/thiết bị thật; build không thay nghiệm thu.
- [ ] Step3: Manage đối chiếu diff cuối với outlist/debug/combine-time/me-n/me-15/manage-git/run/cameraid/updater. Không sửa FaceID/updater nếu không có dependency thật. Test lại read-isolation/SQL2008; No/InputSource/marker0/1/2 và receipt không hồi quy.
- [ ] Step4: Chạy build VS MSBuild `/t:Build /p:Configuration=Debug /p:Platform=AnyCPU /p:GenerateResourceMSBuildArchitecture=CurrentArchitecture /p:OutputPath=<artifacts>/app/ /p:IntermediateOutputPath=<artifacts>/obj/ /clp:ErrorsOnly /nologo`; xác minh fileversion/MVID/hash/x64/.NET4.8.1. Chưa nâng version hay mởapp khi chưa được yêu cầu.
- [ ] Step5: Hướng dẫn pilot: hoàn tất/kiểm kê legacy đang dở, chạy preflight và duyệt migration, cập nhật chương trình đăng ký với WHERE IsLock=0 trước; triển khai bộ app riêng, bật SqlRequests ở một máy, test đầu-cuối với người dùng rồi mới mở rộng. Không để bản đăng ký cũ bypass khóa; không nhận đã sửa app đăng ký khi chưa có source.
- [ ] Step6: Rollback drill LocalDB: dừng nhận yêu cầu mới, chụp SQL/SQLite/claims, xử lý nhóm dở trên bản tương thích, trả app compatibility giữ GroupID/lock guards, Inlist tiếp tục; không restore SQL cũ, không xóa cột/record/partial. Raw27.5.0.5 không có GroupID chỉ là code backup, chưa đủ là bản rollback vận hành.
- [ ] Step7: Gửi báo cáo file/ca test/timing/build/giới hạn và UAT: 2+3→5, Yes→6/No→5+1 chờ, sai mã không khóa, Hủy chưa cân trả khóa, chính đã lưu không trả, đủ tất cả mẻ xanh, hai máy một bên nhận, lỗi SQL rõ remark. Chỉ commit/push/đặt version khi người dùng cho phép; các commit gợi ý ở task trước là mốc đề xuất, không phải ủy quyền Git hiện tại.

## Điều kiện bắt đầu và nghiệm thu

- [ ] Người dùng duyệt Spec và Plan, nhất là các bổ sung GroupID/bảng hỗ trợ và giao diện cả ngày.
- [ ] Xác minh schema thực tế/đơn vị ChemicalQty; có vị trí và người chịu trách nhiệm cập nhật chương trình đăng ký.
- [ ] Chọn cách thực hiện: agent chính thực hiện từng task hoặc subagent-driven; chưa chạy task khi chỉ đang duyệt tài liệu.
- [ ] Mỗi test mới có bằng chứng đỏ→xanh trong bản cô lập; regression đúng giao điểm, không nói hết mọi lỗi chỉ vì build PASS.
- [ ] Người dùng duyệt SQL và UAT thiết bị thật trước triển khai; không tự cam kết lỗi crash combine-time cũ đã hết.

## Tự rà kế hoạch

Đã đối chiếu 9 quy tắc Spec với Task1–7; cả 5 Review Focus đều có test tại task được chỉ định. DTO/API dùng chung được khai báo trước; model bổ sung không thay đổi marker/factory/batch cũ. Những quyết định mới được gắn nhãn đề xuất và nằm ở bước duyệt, không rải TBD hoặc tự thực thi. Phạm vi hiện tại chỉ hai tài liệu; sản phẩm, SQL thực, version và Git history chưa thay đổi.
