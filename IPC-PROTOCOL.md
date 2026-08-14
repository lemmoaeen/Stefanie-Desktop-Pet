# Desktop Pet Friends 本地 IPC 协议 v1

该协议用于同一 Windows 用户会话中的桌宠发现、状态交换和互动请求。它不联网，不监听端口，不接受可执行代码。

协议发现范围是整个当前桌面会话，不按像素距离、屏幕边界或显示器数量过滤。客户端可以按位置排序目标，但不应仅因距离较远而拒绝互动。

## 发现路径

桌宠每 0.5–1 秒更新一次自己的注册表节点：

```text
HKCU\Software\DesktopPetFriends\Protocol\v1\Peers\<InstanceId>
```

连续 5 秒没有更新的节点应视为离线。退出时应删除自己的节点。

## 在线状态字段

| 名称 | 类型 | 含义 |
|---|---|---|
| `ProtocolVersion` | DWORD | 当前为 `1` |
| `InstanceId` | String | 当前进程内唯一、可作为注册表子键的 ID |
| `ApplicationId` | String | 应用标识，例如 `Stefanie`、`Haerin` |
| `CharacterName` | String | 展示名称，可包含当前形象 |
| `ProcessId` | DWORD | 发布者进程 ID |
| `Left`、`Top`、`Width`、`Height` | String | WPF DIP 坐标与尺寸，使用 invariant 数字格式 |
| `State` | String | `neutral`、`dragging`、`blinking`、`idle-action`、`singing`、`playing-music`、`interacting`、`running-together`、`do-not-disturb` 等 |
| `InteractionEnabled` | DWORD | `1` 表示允许互动 |
| `DoNotDisturb` | DWORD | `1` 表示拒绝互动请求 |
| `CooldownSeconds` | DWORD | 互动冷却秒数 |
| `CooldownUntilUtcTicks` | QWORD | 下次可互动的 UTC ticks |
| `UpdatedUtcTicks` | QWORD | 最近心跳 UTC ticks |
| `Capabilities` | MultiString | 当前支持的能力列表 |

v1 标准能力为：

```text
wave
approach
photo
run-together
```

## 请求收件箱

请求方在目标桌宠节点下创建唯一子键：

```text
HKCU\Software\DesktopPetFriends\Protocol\v1\Peers\<TargetInstanceId>\Inbox\<RequestId>
```

请求字段：

| 名称 | 类型 | 含义 |
|---|---|---|
| `ProtocolVersion` | DWORD | 当前为 `1` |
| `Kind` | String | `Wave`、`Approach`、`Photo`、`RunTogether` |
| `CreatedUtcTicks` | QWORD | 创建时间；超过 15 秒必须丢弃 |
| `UserInitiated` | DWORD | `1` 表示用户从菜单主动请求；手动请求不受互动冷却限制，但仍受勿扰、互动关闭和忙碌状态约束 |
| `SourceInstanceId` | String | 请求方实例 ID |
| `SourceApplicationId` | String | 请求方应用 ID |
| `SourceCharacterName` | String | 请求方角色名称 |
| `SourceLeft`、`SourceTop`、`SourceWidth`、`SourceHeight` | String | 请求时的位置与尺寸快照 |
| `SourceState` | String | 请求时的状态 |

目标桌宠处理或拒绝请求后应删除该请求子键。勿扰、禁用互动或过期请求不得触发动作。

## 第三方接入规则

1. 只操作自己的在线节点和目标节点的 `Inbox`，不得改写其他桌宠的状态字段。
2. 使用唯一 `InstanceId` 和 `RequestId`，推荐包含进程 ID 与 GUID。
3. 发起请求前检查目标的在线时间、能力和勿扰状态。自动请求还应检查冷却时间；明确由用户触发的请求可设置 `UserInitiated=1` 绕过双方冷却。
4. 所有坐标均采用 WPF 设备无关像素；不同 UI 框架应换算后发布。
5. 未识别字段应忽略，以便协议向后兼容；新增能力使用小写短横线名称。
6. 不得在注册表中写入脚本、命令或远程 URL。本协议只交换数据与动作名称。

共享实现位于 [`PetInteraction.cs`](./PetInteraction.cs)，第三方 C# 桌宠可以直接参考其 `PetPresence`、`PetInteractionRequest` 和 `PetInteractionBridge` 数据结构。

主动请求可使用 `RequestNearestDetailed` 获取精确结果，包括已发送、目标忙碌/勿扰、没有在线目标或目标不支持该动作。该方法写入 `UserInitiated=1`，不受双方冷却限制；原有返回 `bool` 的 `RequestNearest` 仍保留，便于旧版第三方客户端继续接入。
