# Agent 不绑定模型，工具绑定合并为 AgentTool 单表

主流产品（Dify、Coze、Open WebUI、Microsoft Agent Framework）的 Agent 都绑定模型；本系统**不绑**：模型在运行时选择，Agent 上的模型选项（`AgentOptions`，直接复用 Microsoft.Extensions.AI 的类型）只是默认值，运行时可调整，不支持的选项由框架层按模型能力做 best-effort 映射。工具绑定原来拆成 `AgentToolPackage`（独立聚合根）→ `AgentTool` 两层；决定合并为 Agent 聚合内**唯一的一级子集合** `AgentTool`（`AgentId` / `Type` / `TargetId`）：`Type = ToolPackage` 表示整包绑定，包内全部工具（含之后新增的）生效、不记录具体工具；`Type = Tool` 表示只绑定单个工具。形状与 OpenAI Responses 的 `mcp_server` + `allowed_tools`（不填 = 该服务全部工具）同构。

## Considered Options

- **Agent 绑定模型**（主流做法）：本系统的模型在运行时选择，绑了反而要回答「绑哪个提供方、哪种协议」。
- **三层 Agent → AgentToolPackage → AgentTool**：最直觉，但聚合三层需要两级预加载，是 ADR 0006 否决过的结构。
- **两张表都挂在 Agent 一级，`AgentTool` 靠 `ToolPackageId` 隐式归属于绑定行**：多一张表、一个集合，绑定行与工具行的从属关系靠外部 id 隐式表达。
- **只留 `AgentTool(AgentId, ToolId)`，整包绑定在绑定时展开为快照**（Dify / Claude Code 形态）：包以后新增的工具不生效，与「全选即整包」的语义矛盾。

## Consequences

- `AgentTool` 从聚合根改为 Agent 聚合内子实体（`FullAuditedEntity`），`AgentToolPackage` 表删除；dev 库旧数据清空，不写数据迁移。
- 聚合内不变量只有「同一 `(Type, TargetId)` 不重复」；「引用的工具包 / 工具存在」「同一工具包没有既整包绑定又单选其工具」放 Handler。
- 接口与前端：Agent 表单第二步行是「分类 → 工具包」分组平铺的勾选列表，工具包行勾「整包」即绑定全部工具，勾单个工具即单选；提交时拍平成 `{ type, targetId }` 行。（2026-11-28 修订，spec 0011：选择树改为「工具包 → 工具」两层，不再按分类分组——分类只是工具包列表的检索维度，勾选工具时用不上。）
- 工具删除时的「被 Agent 引用拒删」改为只查 `Type = Tool` 的行；整包绑定不计——包里少一个工具只是不生效，不需要守护。
- 保存 Agent 时不校验模型选项是否被模型支持。新建 Agent 保存后若绑定的工具里有声明了参数的，前端跳转到独立的「工具参数」模块并自动打开批量新增弹窗预选这些工具；编辑不检测。用户工具配置是「用户 + 工具」维度的独立聚合，与 Agent 无关。（2026-12-01 修订，见下节。）

## 修订：工具参数配置从「用户维度」改为 Agent 聚合内子实体（2026-12-01）

用户工具配置（`UserToolConfiguration`：`UserId + ToolId + Values` 独立聚合根）改为 **Agent 工具配置**（`AgentToolConfiguration`：`AgentId + ToolId + Values`，Agent 聚合内与 `AgentTool` 并列的一级子实体），删除 `UserToolConfigurations` 整套（实体 / 用例 / 端点 / DTO / 缓存模型 / 前端「工具参数」页）。

按聚合边界三条核对：配置与「Agent 绑定该工具」之间存在不变量（配置只对已绑定的工具有意义，解绑即失效）；它没有独立用例与独立 DTO（随 Agent 一起提交）；随 Agent 聚合一起加载、无特殊加载代码——所以是子实体而不是独立聚合根。

考虑过的替代：

- **保留独立聚合根，只把 `UserId` 换成 `AgentId`**：配置与绑定分属两个聚合，「解绑工具要清理配置」需要跨聚合写，且保存 Agent 后还得跳第二个入口配置参数，流程断成两段。
- **配置存进 `AgentTool` 行的 json 列**：整包绑定行不对应具体工具，无处可存；且解绑单个工具与配置耦合在同一行。

后果：

- 配置一律按具体 `ToolId` 存，与绑定形态无关：整包绑定下包内带参数工具填了值就是一条 `(AgentId, ToolId, Values)`；包以后新增带参数的工具，Agent 没有它的配置 → 运行时不挂载并提示，不需要回头改 Agent。
- 配置随 Agent 提交整体同步（按 `ToolId` 为键：已存在的保留并更新值，新出现的追加，未提交的移除）；解绑工具、整包取消转单选，都靠前端只提交仍生效工具的配置完成，不做单独的解绑清理。
- 校验口径：聚合内不变量只有「同一 `ToolId` 只配一次」；「工具存在」「在本次提交的绑定集内（单绑的 + 整包包内的）」「工具声明了参数」放 Handler；**必填参数是否有值不在 Handler 校验**——允许先建 Agent 稍后配，前端行内标红并提交前弹确认「这些工具将不会被挂载」，运行时按工具**当前**定义解析：必填缺值不挂载、多余 code 丢弃。工具改了参数定义不做同步逻辑，不做「被 Agent 配置引用拒改」守护。
- 接口与前端：`CreateAgentDto` / `UpdateAgentDto` 新增 `ToolConfigurations: [{ toolId, values }]`，`AgentDetailDto` 回显，`AgentItemDto` 不带；Agent 表单第二步行内配置——勾选带参数的工具时该行展开参数字段，整包绑定在包行下展开包内带参数工具的字段；保存即配置完成，删除「保存后跳转工具参数页」流程与 `/tool-configurations` 路由。
- 运行时：`ToolResolver` 不再按 `UserId` 查配置，直接读 `agent.ToolConfigurations`；MCP 连接池键从用户 Id 换成 `AgentId`（有参数的工具 = Agent 专属连接），`ToolWarmer` 同理。
- 迁移：新迁移删 `UserToolConfigurations` 表、建 `AgentToolConfigurations`（`AgentId` 级联外键，`(AgentId, ToolId)` 非唯一索引——同一 Agent 上「解绑 → 再绑回同一工具」会留下软删行，唯一索引会撞键，沿 ADR 0001；「同一工具只配一次」由聚合内断言保证），dev 库旧数据清空不迁移。
