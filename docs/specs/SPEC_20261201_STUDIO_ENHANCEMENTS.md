# SPEC_20261201_STUDIO_ENHANCEMENTS — ECCSELECTION Studio 三段式強化項目排序與架構規格書

- **文件編號**：`SPEC_20261201_STUDIO_ENHANCEMENTS`
- **建立日期**：2026-12-01
- **撰寫角色**：SA Agent
- **目標專案**：`ECCSELECTION`（`ECCSELECTION.slnx`）
- **狀態**：待人類確認（Human-in-the-Loop Gate）

---

## 1. 背景與目標

本規格書將先前盤點建議之「三段強化項目（共 8 項）」依據**系統韌性優先、低風險高收益先行、核心資料契約先行、工程自動化收尾**的原則進行排序，定義分波執行藍圖（**Wave 1 → Wave 2 → Wave 3**），並明確規範每一波的寫入邊界、資料模型與 API 契約、驗收標準與強制品質閘門。

### 1.1 納入排序之 8 項需求總覽

| 原段別 | 項次 | 項目名稱 | 排定波次 | 核心價值 |
| :--- | :---: | :--- | :---: | :--- |
| 第一段 | 1 | GitHub 同步進度可視化、逾期 `SyncLogs` 自動清理與二次增量同步測試 | **Wave 1A** | 消除同步卡死假象與長等待黑盒，確保增量同步冪等性 |
| 第一段 | 2 | v1.6 3D UI 細節微調（`.i3d-score-gauge` 邊界與 `/Catalog` 按鈕防折行） | **Wave 1B** | 修正超長名稱卡片排版擠壓與響應式按鈕折行瑕疵 |
| 第二段 | 3 | LLM 運作模式透明化與單鍵連線診斷 | **Wave 2A** | 明確區分 Gemini LLM 與確定性降級模式，提供即時連線診斷 |
| 第二段 | 4 | 匯出包靜態驗證（Bundle Lint） | **Wave 2B** | 打包前後自動驗證 `.claude/settings.json` 與 `SKILL.md` frontmatter |
| 第二段 | 5 | 專案配置（Preset）儲存與 Diff 比對 | **Wave 2C** | 本機 SQLite 保存使用者問券與元件選取歷史，支援與最新推薦比對 |
| 第二段 | 6 | 內建精選套件（`BuiltInEcc`）生態系擴充（`.NET MVC`、`Android Kotlin`） | **Wave 2C** | 補強上游較弱之企業/行動技術棧，對齊 `WizardCompatibility` |
| 第三段 | 7 | `BuiltInEcc` 跨分支同步自動化（MCP 與發佈腳本強化） | **Wave 3A** | 確保 `src/ECCSELECTION.Web/BuiltInEcc/` 與 `docs/builtin-ecc/` 一致 |
| 第三段 | 8 | GitHub Actions CI/CD 工作流程與測試覆蓋率門檻 | **Wave 3B** | 自動化執行建置、格式、測試覆蓋率門檻與安全掃描 |

---

## 2. 總體分波執行順序與依賴關係

```mermaid
flowchart LR
    W1A["Wave 1A: 同步進度可視化 + 逾期清理 + 增量同步測試"] --> W2A["Wave 2A: LLM 模式透明化 + 單鍵連線診斷"]
    W1B["Wave 1B: 3D UI 細節微調 (Result / Catalog)"] --> W2A
    W2A --> W2B["Wave 2B: 匯出包靜態驗證 (Bundle Lint)"]
    W2B --> W2C["Wave 2C: Preset 儲存與 Diff + BuiltInEcc 擴充"]
    W2C --> W3A["Wave 3A: BuiltInEcc 跨分支同步自動化 (MCP)"]
    W3A --> W3B["Wave 3B: GitHub Actions CI/CD + 覆蓋率門檻"]
```

### 2.1 分波執行紀律（嚴禁跳步）
每一波（或子波）均須獨立走完專案工作流程：
1. **實作**：後端 Agent（`Services/`、`Models/`、`Data/`、`Program.cs`）、前端/MVC Agent（`Controllers/`、`Views/`、`wwwroot/`）、MCP/CI Agent（`tools/ECCSELECTION.Mcp/`、`.github/`、依該波授權範圍）。
2. **測試**：測試 Agent 於 `tests/ECCSELECTION.Tests/` 補齊對應 xUnit 單元測試。
3. **審查與品質閘門**：執行 `powershell -ExecutionPolicy Bypass -File scripts/quality-gate.ps1`（或 `eccselection` MCP `run_quality_gate`），4 項檢查全數通過。
4. **實機驗證**：凡涉及 `Views/`、`Controllers/`、`wwwroot/` 異動之波次，須於 `http://localhost:5109` 實機驗證。
5. **文件同步**：於各波收尾更新 `DEVELOPMENT_STATUS.md`。

---

## 3. Wave 1 — 已列管體驗與韌性細節（項目 1、2）

### 3.1 Wave 1A：GitHub 同步進度可視化、逾期 `SyncLogs` 清理與二次增量同步驗證

#### 3.1.1 需求與商業規則
1. **逾期 `SyncLogs` 自動清理**：
   - 針對 `SyncLogs` 中 `Status == SyncStatus.Running` 且 `CompletedAt == null` 的殘留紀錄（例如程式異常中止造成），定義逾時門檻（預設 `15` 分鐘，可透過 `GitHubSyncOptions.StaleRunningTimeoutMinutes` 設定，預設值 `15`）。
   - 於以下兩個時機執行冪等清理：
     - 應用程式啟動初始化階段（`Program.cs` 初始化 scope 內呼叫清理方法）。
     - 每次 `GitHubSyncService.SyncAsync` 開始建立新 `SyncLog` 之前（僅清理 `StartedAt < DateTime.UtcNow.AddMinutes(-timeoutMinutes)` 之舊紀錄，避免誤殺剛啟動之正常任務）。
   - 清理結果：將符合條件的紀錄標記為 `Status = SyncStatus.Failed`、`CompletedAt = DateTime.UtcNow`，並於 `ErrorMessage` 附加說明（例如 `"同步任務逾時或程序異常中斷，系統已自動結案清理。"`）。
2. **同步進度可視化（`/Sync`）**：
   - 新增輕量級進度狀態追蹤服務（`ISyncProgressTracker` / `SyncProgressSnapshot`，Singleton 記憶體追蹤，不頻繁寫入 SQLite 造成鎖定）：
     - 記錄欄位：`SyncLogId`、`IsRunning`、`Phase`（`Idle` / `CleaningStale` / `FetchingTree` / `ProcessingItems` / `ArchivingRemoved` / `Completed` / `Failed`）、`TotalItems`、`ProcessedItems`、`AddedCount`、`UpdatedCount`、`SkippedCount`、`CurrentPath`、`StartedAtUtc`、`LastUpdatedAtUtc`。
   - `SyncController` 提供 `[HttpGet]` JSON 端點 `GET /Sync/Status`（回傳 `SyncProgressSnapshot` 與最近一筆 `SyncLog` 摘要）。
   - `Views/Sync/Index.cshtml`：
     - 當點擊「立即從 GitHub 同步」或偵測到 `IsRunning == true` 時，顯示 3D 進度條與即時階段文字（每 `1000ms` 輪詢 `/Sync/Status`，支援防重複提交 disabled 狀態）。
     - 同步完成或失敗後自動重新整理頁面或更新時間軸與 `TempData` 提示。
   - **重要相容性契約**：保留原有 `[HttpPost] [ValidateAntiForgeryToken] SyncController.Trigger(string? returnUrl, CancellationToken)` 同步表單提交行為與回傳導向，確保既有 `SyncControllerTests` 與無 JS 環境完全相容；前端透過 `fetch` + `FormData`（帶 `__RequestVerificationToken`）或背景輪詢配合既有端點運作。
3. **二次增量同步測試與驗證**：
   - 於 `tests/ECCSELECTION.Tests/Services/GitHubSyncServiceTests.cs` 補齊：
     - 第一次完整同步後，第二次同步時若 SHA 未變更：`UpdatedCount == 0`、`AddedCount == 0`、`LastSyncedAt` 更新、不重複呼叫 `EnrichSummaryZhAsync` 與 Raw URL 下載。
     - 第二次同步時若部分元件 SHA 變更且 `IsManuallyEdited == true`：僅更新 `Sha` / `DescriptionEn` / `RawUrl` / `HtmlUrl` / `LastSyncedAt`，嚴格保留人工欄位（`SummaryZh`、`SdlcRoles`、`TechStacks`、`ArchStyles`、`UsageGuide`）。
     - 第二次同步時若上游移除部分檔案：標記 `IsActive = false` 且 `RemovedCount` 正確遞增。
     - 逾期 `SyncLogs`（`Running` + `CompletedAt == null` + 超過門檻）自動標記為 `Failed` 之單元測試。

#### 3.1.2 Wave 1A 寫入邊界
- **後端**：
  - `src/ECCSELECTION.Web/Options/GitHubSyncOptions.cs`（新增 `StaleRunningTimeoutMinutes`）
  - `src/ECCSELECTION.Web/Services/Interfaces/IGitHubSyncService.cs`（新增 `CleanupStaleRunningLogsAsync`）
  - `src/ECCSELECTION.Web/Services/Interfaces/ISyncProgressTracker.cs`（新增介面與 `SyncProgressSnapshot`）
  - `src/ECCSELECTION.Web/Services/SyncProgressTracker.cs`（新增實作）
  - `src/ECCSELECTION.Web/Services/GitHubSyncService.cs`（整合逾期清理與進度回報）
  - `src/ECCSELECTION.Web/Program.cs`（註冊 `ISyncProgressTracker` Singleton 與啟動時呼叫逾期清理）
- **前端 / MVC**：
  - `src/ECCSELECTION.Web/Controllers/SyncController.cs`（新增 `[HttpGet] Status` JSON 端點）
  - `src/ECCSELECTION.Web/Views/Sync/Index.cshtml`（新增進度面板與輪詢腳本）
- **測試**：
  - `tests/ECCSELECTION.Tests/Services/GitHubSyncServiceTests.cs`
  - `tests/ECCSELECTION.Tests/Controllers/SyncControllerTests.cs`

---

### 3.2 Wave 1B：v1.6 3D UI 細節微調

#### 3.2.1 需求與調整規格
1. **`/Wizard/Recommend`（`Views/Wizard/Result.cshtml`）超長名稱卡片右側 `.i3d-score-gauge` 邊界微調**：
   - 在 `src/ECCSELECTION.Web/wwwroot/css/icon3d.css`：
     - `.i3d-score-gauge` 加上 `flex-shrink: 0; white-space: nowrap;`。
     - `.i3d-component-card` 加上 `overflow: hidden;` 確保任何子元素不溢出圓角邊界。
   - 在 `src/ECCSELECTION.Web/Views/Wizard/Result.cshtml`（所有包含 `.i3d-score-gauge` 的卡片 header，包含 Lead Agent、Paired Components、Other Candidates、Fallback List）：
     - 確保左側容器具備 `min-w-0 flex-grow-1`，標題具備 `text-truncate` 或 `text-break`，右側 `.i3d-score-gauge` 具備 `flex-shrink-0`，避免超長檔名/元件名稱將能量條擠出卡片右邊框或壓縮能量格。
2. **`/Catalog`（`Views/Catalog/Index.cshtml`）篩選列按鈕文字防折行**：
   - 針對 `Views/Catalog/Index.cshtml` 第 55-62 行篩選表單操作列：
     - 為 `篩選` 與 `重設` 按鈕加上 `text-nowrap flex-shrink-0`，並調整欄位響應式配置（如 `flex-wrap` / `align-items-center` 與 checkbox label `text-nowrap`），確保在 `1280px`、`992px` 與窄螢幕下按鈕文字皆不折行成直排。

#### 3.2.2 Wave 1B 寫入邊界
- **前端 / MVC**：
  - `src/ECCSELECTION.Web/wwwroot/css/icon3d.css`
  - `src/ECCSELECTION.Web/Views/Wizard/Result.cshtml`
  - `src/ECCSELECTION.Web/Views/Catalog/Index.cshtml`
- **測試**：
  - `tests/ECCSELECTION.Tests/Views/Icon3DVisualizationContractTests.cs`（補充契約斷言：`.i3d-score-gauge` 含 `flex-shrink: 0`、`/Catalog` 按鈕含 `text-nowrap`）

---

## 4. Wave 2 — 功能與產品力延伸（項目 3、4、5、6）

### 4.1 Wave 2A：LLM 運作模式透明化與單鍵連線診斷（項目 3）

#### 4.1.1 需求與 API 契約
1. **運作模式透明化**：
   - 定義統一狀態模型 `LlmRuntimeStatusViewModel`：
     - `IsConfigured`（`bool`：`Enabled && !string.IsNullOrWhiteSpace(ApiKey)`）
     - `Mode`（`string`：`"GeminiNative"` / `"OpenAiCompatible"` / `"DeterministicFallback"`）
     - `ModeDisplayName`（`string`：如 `"Gemini 原生 LLM 模式"`、`"OpenAI 相容 LLM 模式"`、`"確定性規則降級模式（未設定 Key）"`）
     - `EndpointHost`（`string`：僅顯示 host 與 path，**嚴禁回傳 ApiKey 或任何遮罩前綴以外之敏感片段**）
     - `Model`（`string`）
   - 於 `/Wizard/Index`、`/Wizard/Result` 與 `/Sync/Index` 明確顯示目前運作模式徽章（含 3D Pod 狀態指示）。
2. **單鍵連線診斷（Ping / Diagnostic）**：
   - `IGeminiCurationService` 新增 `Task<LlmConnectionTestResult> TestConnectionAsync(CancellationToken cancellationToken = default)`：
     - 回傳 `LlmConnectionTestResult(bool Success, string Mode, string Model, long LatencyMs, string Message, string? ErrorDetail)`。
     - 若未設定 API Key，立即回傳 `Success = false` 與明確引導訊息（不發出外部 HTTP 請求）。
     - 若已設定，透過 `LlmClientHelper.SendPromptAsync` 發送極簡探測 Prompt（`maxTokens = 16`, `timeout = 10s`），量測往返延遲 `LatencyMs` 並捕獲 HTTP/逾時例外（嚴禁空 `catch`，須記錄日誌並轉為使用者可讀診斷訊息）。
   - `WizardController` 新增 `[HttpPost] [ValidateAntiForgeryToken] TestLlmConnection(CancellationToken cancellationToken)` 回傳 JSON（`LlmConnectionTestResult`）。
   - `/Wizard/Index` 與 `/Sync/Index` 提供「測試 LLM 連線」按鈕與即時診斷結果顯示區（顯示成功/失敗、模式、模型、延遲 ms）。

#### 4.1.2 Wave 2A 寫入邊界
- **後端**：
  - `src/ECCSELECTION.Web/ViewModels/LlmDiagnosticsViewModels.cs`（新增 `LlmRuntimeStatusViewModel`、`LlmConnectionTestResult`）
  - `src/ECCSELECTION.Web/Services/Interfaces/IGeminiCurationService.cs`
  - `src/ECCSELECTION.Web/Services/GeminiCurationService.cs`
- **前端 / MVC**：
  - `src/ECCSELECTION.Web/Controllers/WizardController.cs`
  - `src/ECCSELECTION.Web/Controllers/SyncController.cs`
  - `src/ECCSELECTION.Web/Views/Wizard/Index.cshtml`
  - `src/ECCSELECTION.Web/Views/Sync/Index.cshtml`
- **測試**：
  - `tests/ECCSELECTION.Tests/Services/GeminiCurationServiceTests.cs`
  - `tests/ECCSELECTION.Tests/Controllers/WizardControllerTests.cs`

---

### 4.2 Wave 2B：匯出包靜態驗證（Bundle Lint，項目 4）

#### 4.2.1 需求與商業規則
在 `HarnessBundleService.BuildBundleZipAsync` 寫入 ZIP 檔案前（或透過獨立 `IBundleLintService`），對即將打包之內容進行靜態結構驗證：
1. **`.claude/settings.json` 結構驗證**（當選項啟用產生 Claude Code 設定時）：
   - 驗證可成功透過 `JsonDocument.Parse` 解析。
   - 驗證包含 `permissions` 物件及非空 `permissions.deny` 陣列，且必要高風險拒絕規則存在。
2. **`SKILL.md` Frontmatter 合法性驗證**：
   - 掃描所有即將寫入 ZIP 的 `SKILL.md` 條目（包含外部下載與 `BuiltInEcc` 內建技能）。
   - 驗證開頭是否包含 `--- ... ---` YAML frontmatter，且至少具備非空 `name` 與 `description` 欄位（可重用 `YamlDotNet` 解析，無效或缺失時記錄 Warning）。
3. **跨平台腳本與關鍵護欄檔案存在性檢查**：
   - 若啟用 `IncludeGitPreCommitHook`，驗證 `scripts/install-hooks.ps1` 與 `scripts/install-hooks.sh` 皆存在於 ZIP 條目中且非空。
4. **非阻塞降級與報告輸出契約**：
   - 驗證結果不應無故阻斷使用者下載（除非發生嚴重的內部組裝錯誤），而是產出結構化 `BundleLintReport`：
     - 寫入 ZIP 根目錄 `BUNDLE_LINT_REPORT.json`（含 `passed`、`checkedEntries`、`errors`、`warnings`、`checkedAtUtc`）。
     - 若有任何 Error 或 Warning，額外寫入人類可讀 `BUNDLE_LINT_WARNINGS.txt`（與既有 `DOWNLOAD_ERRORS.txt` 並存）。
   - 提供 `IBundleLintService` 與獨立 `ValidateBundleEntries(IReadOnlyDictionary<string, string> entries)` 供單元測試直接驗證，並在 `WizardController` 提供 `[HttpPost] [ValidateAntiForgeryToken] LintBundlePreview(...)`（可選預檢）或於 `BuildBundleZipAsync` 自動附帶報告。

#### 4.2.2 Wave 2B 寫入邊界
- **後端**：
  - `src/ECCSELECTION.Web/Services/Interfaces/IBundleLintService.cs`（新增）
  - `src/ECCSELECTION.Web/Services/BundleLintService.cs`（新增）
  - `src/ECCSELECTION.Web/Services/HarnessBundleService.cs`（整合 `IBundleLintService` 並寫入 `BUNDLE_LINT_REPORT.json`）
  - `src/ECCSELECTION.Web/Program.cs`（註冊 `IBundleLintService`）
- **測試**：
  - `tests/ECCSELECTION.Tests/Services/BundleLintServiceTests.cs`（新增）
  - `tests/ECCSELECTION.Tests/Services/HarnessBundleServiceTests.cs`（驗證 ZIP 內含 `BUNDLE_LINT_REPORT.json`）

---

### 4.3 Wave 2C：專案配置（Preset）儲存與 Diff 比對 ＋ `BuiltInEcc` 生態系擴充（項目 5、6）

#### 4.3.1 項目 5：專案配置（Preset）儲存與 Diff 比對
1. **資料模型異動（`Models/ProjectPreset.cs` & `AppDbContext.cs`）**：
   - 新增 `ProjectPreset` 實體：
     - `Id` (`int`, PK)
     - `Name` (`string`, MaxLength 120, Required)
     - `Description` (`string?`, MaxLength 500)
     - `ProjectType` (`string`, MaxLength 32, Required)
     - `ProjectLifecycle` (`string`, MaxLength 32, Required)
     - `ArchStyle` (`string`, MaxLength 32, Required)
     - `TechStacksJson` (`string`, Required — 序列化 `List<string>`)
     - `SdlcRolesJson` (`string`, Required — 序列化 `List<string>`)
     - `SelectedComponentPathsJson` (`string`, Required — 以 `EccComponent.Path` 唯一鍵保存已選取元件清單，確保跨資料庫重建或同步後仍可精確比對)
     - `AssemblyOptionsJson` (`string?` — 保存 `HarnessAssemblyOptionsViewModel` 預設組裝選項)
     - `CreatedAtUtc` (`DateTime`)
     - `UpdatedAtUtc` (`DateTime`)
   - **SQLite 既有資料庫相容遷移**：因本專案使用 `db.Database.EnsureCreated()`（無 EF Migrations），須於 `Program.cs` 初始化階段執行冪等 DDL：`CREATE TABLE IF NOT EXISTS "ProjectPresets" (...)`，確保舊有本機 `eccselection.db` 升級不報錯。
2. **服務與比對契約（`IPresetService` / `PresetService`）**：
   - `SavePresetAsync`、`GetPresetsAsync`、`GetPresetByIdAsync`、`DeletePresetAsync`。
   - `CompareWithRecommendationAsync(int presetId, WizardRequestViewModel? overrideRequest, CancellationToken)`：
     - 以 `Preset` 儲存之條件重新執行 `RecommendationService.RecommendAsync`（支援最新啟用知識庫）。
     - 產出 `PresetDiffViewModel`：
       - `OnlyInPreset`（歷史有選、最新推薦未包含之元件 Path 與狀態，標註是否已下架 `IsActive == false`）
       - `OnlyInLatest`（最新推薦新增之元件）
       - `InBoth`（兩者皆包含之元件，標註分數或摘要變化）
3. **MVC Controller 與 UI**：
   - 新增 `PresetsController`（或整合於 `WizardController`，建議獨立 `PresetsController` 維持單一職責：`Index`、`Save`、`Load`、`Diff`、`Delete`，所有寫入動作皆具 `[ValidateAntiForgeryToken]`）。
   - `/Wizard/Result` 提供「儲存為專案 Preset」表單；`/Presets` 提供歷史 Preset 卡片清單、一鍵套用至 `/Wizard` 與「與最新知識庫進行 Diff 比對」視覺化檢視。

#### 4.3.2 項目 6：內建精選套件（`BuiltInEcc`）生態系擴充
1. **擴充範圍（對齊 `BuiltInEcc/roblox/` 模式）**：
   - **`.NET MVC`（`dotnet` / `MVC`）**：
     - `src/ECCSELECTION.Web/BuiltInEcc/dotnet-mvc/agents/dotnet-mvc-architect.md`
     - `src/ECCSELECTION.Web/BuiltInEcc/dotnet-mvc/rules/efcore-sqlite-discipline.md`
     - `src/ECCSELECTION.Web/BuiltInEcc/dotnet-mvc/skills/aspnet-mvc-antiforgery/SKILL.md`
   - **`Android Kotlin`（`kotlin` / `MVVM`）**：
     - `src/ECCSELECTION.Web/BuiltInEcc/android-kotlin/agents/android-kotlin-architect.md`
     - `src/ECCSELECTION.Web/BuiltInEcc/android-kotlin/rules/kotlin-coroutines-stateflow.md`
     - `src/ECCSELECTION.Web/BuiltInEcc/android-kotlin/skills/jetpack-compose-mvvm/SKILL.md`
   - 所有新增 `SKILL.md` 必須通過 Wave 2B 的 Bundle Lint frontmatter 檢查。
2. **Seeder 與相容性對齊**：
   - 更新 `BuiltInEccSeeder.cs`，冪等寫入上述 `builtin/dotnet-mvc/...` 與 `builtin/android-kotlin/...` 元件定義。
   - 檢查並對齊 `WizardCompatibility.cs`（確認 `Web` 允許 `dotnet` + `MVC`，`Mobile` 允許 `kotlin` + `MVVM`），確保無需破壞既有規則即可被問券精準推薦。

#### 4.3.3 Wave 2C 寫入邊界
- **後端**：
  - `src/ECCSELECTION.Web/Models/ProjectPreset.cs`（新增）
  - `src/ECCSELECTION.Web/Data/AppDbContext.cs`（新增 `DbSet<ProjectPreset>` 與 Entity 設定）
  - `src/ECCSELECTION.Web/Data/BuiltInEccSeeder.cs`（擴充 `.NET MVC` 與 `Android Kotlin` 定義）
  - `src/ECCSELECTION.Web/BuiltInEcc/dotnet-mvc/...`、`src/ECCSELECTION.Web/BuiltInEcc/android-kotlin/...`（新增靜態 Markdown 資產）
  - `src/ECCSELECTION.Web/Services/Interfaces/IPresetService.cs`、`src/ECCSELECTION.Web/Services/PresetService.cs`（新增）
  - `src/ECCSELECTION.Web/ViewModels/PresetViewModels.cs`（新增）
  - `src/ECCSELECTION.Web/Program.cs`（註冊 `IPresetService` 與冪等補建 `ProjectPresets` 資料表）
- **前端 / MVC**：
  - `src/ECCSELECTION.Web/Controllers/PresetsController.cs`（新增）
  - `src/ECCSELECTION.Web/Views/Presets/Index.cshtml`、`Diff.cshtml`（新增）
  - `src/ECCSELECTION.Web/Views/Wizard/Result.cshtml`（新增儲存 Preset 入口）
  - `src/ECCSELECTION.Web/Views/Shared/_Layout.cshtml`（導覽列新增 Preset 入口）
- **測試**：
  - `tests/ECCSELECTION.Tests/Services/PresetServiceTests.cs`（新增）
  - `tests/ECCSELECTION.Tests/Controllers/PresetsControllerTests.cs`（新增）
  - `tests/ECCSELECTION.Tests/Data/BuiltInEccSeederTests.cs`（擴充驗證新增 `.NET MVC` 與 `Android Kotlin` 資產與 DB 種子）

---

## 5. Wave 3 — 雙版本維運與工程自動化（項目 7、8）

### 5.1 Wave 3A：`BuiltInEcc` 跨分支同步自動化（項目 7）

#### 5.1.1 需求與設計契約
1. **問題背景**：
   - `BuiltInEccSeeder.cs` 的 `RawBaseUrl` 指向 `main/docs/builtin-ecc/`，而實際內建資產位於 `src/ECCSELECTION.Web/BuiltInEcc/`，且線上簡易版發佈（`gh-pages`）與本機安裝包（`scripts/build-pages-bundle.ps1`）需要確保兩處資產一致。
2. **強化方案**：
   - 強化 `tools/ECCSELECTION.Mcp/Services/PagesSyncService.cs`（與 `scripts/build-pages-bundle.ps1`）：
     - 在打包與發佈前，自動比對 `src/ECCSELECTION.Web/BuiltInEcc/` 與 `docs/builtin-ecc/`（若存在）之檔案清單與內容 SHA-256。
     - 於 `PagesSyncService` 新增選項（或預設校驗步驟）將 `src/ECCSELECTION.Web/BuiltInEcc/` 鏡像同步至 `gh-pages` 對應目錄或 `main` 工作區 `docs/builtin-ecc/`（並於 `dryRun = true` 時回報差異清單 `Warnings` / `UpdatedFiles` 而不寫入）。
     - 確保所有 `BuiltInEcc` 內 `SKILL.md` 皆具備合法 YAML frontmatter，若偵測到缺失則於 `PagesSyncResult.Warnings` 或失敗訊息中攔截。
   - **安全邊界**：嚴禁在 `PagesSyncService` 執行任意外部指令；所有檔案複製與 SHA 比對皆透過 `WorkspaceGuard` 驗證路徑在工作區內。

#### 5.1.2 Wave 3A 寫入邊界
- **MCP / 腳本**：
  - `tools/ECCSELECTION.Mcp/Services/PagesSyncService.cs`
  - `tools/ECCSELECTION.Mcp/Tools/EccSelectionTools.cs`（必要時擴充參數說明，保持向後相容預設值）
  - `scripts/build-pages-bundle.ps1`
- **測試**：
  - `tests/ECCSELECTION.Tests/Mcp/PagesSyncServiceTests.cs`

---

### 5.2 Wave 3B：GitHub Actions CI/CD 工作流程與測試覆蓋率門檻（項目 8）

#### 5.2.1 需求與設計契約
1. **新增 `.github/workflows/ci.yml`**：
   - **觸發條件**：`push`（`main` 分支）與 `pull_request`（目標 `main` 分支）。
   - **執行環境**：`ubuntu-latest`（或依需求設定 `.NET 10 SDK` via `actions/setup-dotnet@v4` + Node.js LTS via `actions/setup-node@v4`）。
   - **CI 步驟（與 `scripts/quality-gate.ps1` 100% 對齊）**：
     1. `dotnet restore ECCSELECTION.slnx`
     2. `dotnet build ECCSELECTION.slnx -warnaserror --no-restore`
     3. `dotnet format ECCSELECTION.slnx --verify-no-changes --no-restore`
     4. `dotnet test ECCSELECTION.slnx --no-build --verbosity normal --collect:"XPlat Code Coverage" --results-directory ./TestResults`
     5. **測試覆蓋率門檻檢查**：解析 `coverage.cobertura.xml` 的 `line-rate`，強制要求總體行覆蓋率不低於設定門檻（建議初始門檻 **70%**，即 `line-rate >= 0.70`，避免脆弱門檻阻斷又具實質保護力），若低於門檻則使 CI 步驟失敗。
     6. `npx --yes ecc-agentshield scan --path . --format text`（安全掃描）。
2. **可選品質閘門腳本對齊**：
   - `scripts/quality-gate.ps1` 可於第 3 步 `dotnet test` 後選擇性印出最新 `coverage.cobertura.xml` 覆蓋率摘要，方便本機開發者對齊 CI 門檻。

#### 5.2.2 Wave 3B 寫入邊界
- **CI / 腳本**：
  - `.github/workflows/ci.yml`（新增）
  - `scripts/quality-gate.ps1`（僅可補充覆蓋率摘要輸出，不得移除既有 4 項檢查）

---

## 6. 安全性設計總則（全波通用）

1. **CSRF 防護**：所有新增或修改之 Controller POST/DELETE 端點（`TestLlmConnection`、`PresetsController.Save/Delete`、`SyncController.Trigger`）必須標註 `[ValidateAntiForgeryToken]`。
2. **機密保護**：
   - `LlmRuntimeStatusViewModel` 與 `/Sync/Status` 不得回傳 `ApiKey`、GitHub Token 或完整連線字串。
   - `appsettings.Development.local.json` 維持排除於 Git 版控與 `eccselection-full.zip` 打包之外。
3. **XSS 與輸入驗證**：
   - Preset 名稱、描述、LLM 診斷錯誤訊息於 Razor View 輸出時一律使用 `@Model.Prop` 自動 HTML 編碼，禁止未經消毒之 `@Html.Raw` 或前端 `innerHTML` 拼接使用者輸入。
   - 路徑操作（`BuiltInEcc` 鏡像、Bundle Lint）須防範路徑遍歷（`..`）。
4. **例外處理**：嚴禁空的 `catch` 區塊；外部 HTTP 或檔案系統例外須記錄 `ILogger` 並轉換為安全的使用者訊息或 `SyncLogs.ErrorMessage`。

---

## 7. 驗收標準與強制品質閘門

每一波交付完成時，必須同時滿足以下條件：
1. **品質閘門（`scripts/quality-gate.ps1`）4 項全數通過**：
   - `dotnet build ECCSELECTION.slnx -warnaserror`：0 警告、0 錯誤。
   - `dotnet format ECCSELECTION.slnx --verify-no-changes --no-restore`：格式完全符合。
   - `dotnet test ECCSELECTION.slnx --no-build --verbosity normal --collect:"XPlat Code Coverage"`：全數測試通過，覆蓋率達標。
   - `npx --yes ecc-agentshield scan --path . --format text`：無阻斷性安全風險。
2. **UI 合約與實機驗證**：
   - 呼叫 `eccselection` MCP `check_ui_contracts` 確認無 `<table>` 殘留、無空 `catch`、無未受保護表單或危險 `innerHTML`。
   - 涉及前端之波次（Wave 1A、1B、2A、2C）須啟動 `http://localhost:5109` 完成實機操作與畫面截圖/DOM 驗證。
3. **文件同步**：完成驗證後由文件同步 Agent 更新 `DEVELOPMENT_STATUS.md`。

---

## 8. 人類確認閘門（Human-in-the-Loop Checklist）

- [ ] 確認三段 8 項強化項目的分波排序（Wave 1A → Wave 1B → Wave 2A → Wave 2B → Wave 2C → Wave 3A → Wave 3B）是否符合預期。
- [ ] 確認 Wave 2C `ProjectPresets` SQLite 相容補建表策略與 `BuiltInEcc`（`.NET MVC`、`Android Kotlin`）擴充範圍。
- [ ] 確認 Wave 3B GitHub Actions CI 覆蓋率門檻（預設 `70%`）是否調整。
- [ ] 核准後，請指示從 **Wave 1A**（或整個 Wave 1）開始依序執行實作與測試。
