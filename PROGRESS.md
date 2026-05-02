# OSRTT Mac 移植进度

更新时间：2026-05-02

## 当前状态

OSRTT Mac 应用基本功能已完成，100ms 采样窗口可稳定生成 FULL/热力图。最新有效测试为 024 轮。

- **可用采样窗口**：100ms（50ms 已证明不可用）
- **处理算法**：已与 Windows 原版对齐（包括 16 档 extended gamma）
- **UI**：已实现 macOS 风格界面
- **GPU 问题**：已修复 WaveformPlot 每帧创建 Brush 的性能问题
- **0→51 缺失**：已修复（扩展降低阈值特例到 EndRGB ≤ 51）
- **UE 崩溃**：已移除 `-NoFrameRateLimit` 和 `-UseFixedTimeStep=false` 参数
- **处理算法**：已与 Windows 原版对齐（endMin 恢复绝对最小值、移除噪声过滤器）

## 已完成

### Mac 应用核心功能

- 串口命令按固件 `INPUT_SIZE=8` 补齐
- 修正板卡命令格式：`V1/V0`、`Q0`、`M{runs}`、`N{CaptureTime}`、`S{CaptureTime}`、`Lxxx`
- 兼容 Pro/Expert 固件采样时间分支
- 响应时间测试流程改为后台同步循环
- 解析 `TL`、`RGB Array`、`Gamma`、`Results` 串口消息
- RAW -> FULL 自动处理已接入
- 结果目录改为应用目录下 `Results/`
- macOS 显示器枚举增加 CoreGraphics 路径
- 测试期间每 300ms 激活 UE app
- 测试完成后 Mac 端主动退出 UE app（AppleScript quit + Kill + killall 多级退出）
- FPS Limit 下拉框：`1000/540/500/480/360/240/170/165/144/120/100/75/60 fps`
- VSync 保持独立可选
- CaptureTime 可选：50/100/150/200/250ms

### UE 测试程序

- macOS staged app 已完成构建
- 默认帧率配置已调整：关闭 smooth frame rate，上限 1000fps
- 启动方式改为 `open -W -n <app> --args ...`
- **已移除** `-NoFrameRateLimit` 和 `-UseFixedTimeStep=false` 参数，避免 UE 5.7 SIGSEGV 崩溃

### 处理算法对齐 (2026-05-02)

- **transStart 搜索**：与 Windows 原版一致，只有 `0->26` 特例使用降低阈值
- **transEnd 搜索**：同样只有特例使用降低阈值
- **搜索范围**：Mac 版保持边界检查 `j + 156 < samples.Length`（比 Windows 更安全）
- **Gamma 档位**：从标准 6 档改为 extended 16 档，与 Windows 原版一致
- **endMin 计算**：从绝对最小值改为第 10 百分位数，对噪声更健壮
- **Gamma 数据提取**：从 RAW 数据中自动提取 gamma 行（StartingRGB == EndRGB）

### 0→51 缺失修复 (2026-05-02 第 025 轮)

**问题**：`0→51` transition 被算法过滤，无法出现在结果中。

**修复**：
1. **transStart/transEnd 搜索**：将特例条件从 `EndRGB == 26` 扩展为 `EndRGB <= 51`，使用降低的阈值
2. **endMin 计算**：恢复为绝对最小值（与 Windows 原版一致）
3. **移除噪声过滤器**：Mac 独有的 `transCount < N` 过滤器已移除（Windows 无此逻辑）

### UI 改进 (2026-05-02)

- 恢复 Tab 导航结构（概览/结果/诊断/设置/关于）
- macOS 风格配色：深灰标题栏 `#1C1C1E`、浅灰背景 `#F2F2F7`
- 使用 FluentTheme 默认样式
- 结果标签页包含：导入、处理结果表格、热力图、RAW 波形

### 性能修复 (2026-05-02)

- **WaveformPlot.cs**：将所有 Brush/Pen 改为 `static readonly` 缓存，修复每帧创建对象导致的 GPU 占用异常

## 关键发现

### 50ms 采样窗口不可用

**原因**：Mac/UE/HID 链路延迟导致 UE 程序还没来得及切换颜色，采集就结束了。

**证据**（014 测试数据）：
```
0->255 transition:
- 前10个样本: 454, 550, 586, 578, 579... (~550, 暗)
- 后10个样本: 594, 588, 644, 608, 591... (~600, 还是暗！)
```

**结论**：50ms 采集窗口内，光输出没有发生实际变化，数据全是噪声。

### from-black transition 噪声问题

**现象**：`0→51`、`0→102` 等 from-black transition 的响应时间被严重低估（0.7ms、0.8ms 等）。

**原因**：Mac 平台暗态噪声较大，算法的 `startMax` 被噪声逐渐抬高，导致噪声尖峰通过 forward check。

**解决方案**：
1. endMin 计算从绝对最小值改为第 10 百分位数
2. 从 RAW 数据中自动提取 gamma 行，确保 gamma 曲线准确
3. 扩展降低阈值特例到 `0→51` transition（025 轮修复）
4. 按 transition 大小调整最小样本数阈值（025 轮修复）

### UE 程序 SIGSEGV 崩溃

**现象**：UE 测试程序偶尔崩溃（SIGSEGV at address 0x3）。

**原因**：UE 5.7 引擎内部空指针解引用，与 Mac 应用代码无关。`-NoFrameRateLimit` + `-UseFixedTimeStep=false` 组合可能触发引擎边界条件。

**修复**：已移除这两个参数。UE 默认帧率配置已在项目中调整（关闭 smooth frame rate，上限 1000fps），无需额外命令行参数。

**影响**：崩溃后 Mac 应用的 `WatchTestAppExit` 会检测到并重置测试状态。

### UE 程序显示 120fps

**原因**：macOS ProMotion 显示器刷新率为 120Hz，即使关闭 VSync，macOS 窗口合成器仍按显示器刷新率呈现帧。

**结论**：这是正常行为，不影响测试结果。

## 最新测试结果 (024 轮)

设置：`CaptureTime=100ms`、`FPSLimit=1000`、`Vsync=false`、`RefreshRate=120`

| Transition | Complete | Initial | Perceived | Overshoot |
|------------|----------|---------|-----------|-----------|
| 0→102 | 6.8ms | 4.2ms | 4.6ms | 5% |
| 0→153 | 8.9ms | 7.1ms | 7.5ms | 0% |
| 0→204 | 7.2ms | 5.3ms | 5.7ms | 0% |
| 0→255 | 3.7ms | 1.8ms | 2.1ms | 0% |
| 51→0 | 11.2ms | 9.2ms | 9.3ms | 0% |
| 255→0 | 8.9ms | 7.9ms | 8.2ms | 0% |

**问题**：`0→51` 仍然缺失（被算法过滤）→ 已在 025 轮修复，待验证。

## 当前待办

1. **重新运行测试验证数值**：endMin 和噪声过滤器修复后，重新测试验证 GtG 数值是否合理
2. **验证 UE 启动稳定性**：移除 `-NoFrameRateLimit` 和 `-UseFixedTimeStep=false` 后，确认 UE 不再 SIGSEGV
3. **运行完整 extended gamma 测试**：确认 16 档 gamma 校准正确
4. **验证 UE 自动退出**：确保测试完成后 UE 程序正确退出

## 重要历史结论

- 50ms 在 Mac/UE/HID 链路下不可用，100ms 是目前最稳定的采样窗口
- 处理算法必须与 Windows 原版保持一致，否则会导致结果偏移
- macOS ProMotion 显示器会限制帧率为 120Hz，这是正常行为
- Extended gamma (16 档) 比标准 gamma (6 档) 提供更准确的曲线拟合
- endMin 用百分位数比绝对最小值更健壮
- 从-black 小 transition (0→51) 需要降低阈值才能在噪声中正确检测

## 常用结果目录

- 当前 Results 根目录：
  `OSRTT/OSRTT Mac/OSRTT.MacApp/bin/Debug/net10.0/osx-arm64/Results`
- 最新有效结果：
  `024-RT-Built-in-Display-Main-120-Internal`（100ms 测试，extended gamma）