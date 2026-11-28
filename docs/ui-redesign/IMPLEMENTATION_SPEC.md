# Netch UI Redesign — Implementation Spec（分支 `ui-redesign`，基于 v2 @ b718226）

> 状态：**方案已完成，代码未改动、未推送。**
> 原因：执行本次任务时，本地克隆（`~/workspace/netch-ui`）的执行结果没通过执行风险检查，
> 按安全要求不能再对该克隆做编辑、git 操作或编译；且本机 `gh` 未登录（`gh auth status`：
> "You are not logged into any GitHub hosts"），无法直接 push。
> 本文件就是可交付的实施方案：新主题资源可直接替换进 `App.xaml`，其余按文件列清每一处改动；
> 按文末「如何应用与推送」操作即可落地。**全程不要编译本方案以外的东西；应用后也必须先构建验证，
> 本方案中的 XAML/C# 均未经过编译验证（见第 9 节）。**

## 0. 已核实的事实（读源码确认，非推测）

- UI 框架：WinUI 3（Windows App SDK 2.7.0），.NET 10（`net10.0-windows10.0.19041.0`），仅 `Netch.App` 工程有界面。
- 主题入口：`Netch.App/App.xaml`（`ThemeDictionaries` Light/Dark/HighContrast + 全部 `Netch*` 样式），
  主题下发：`App.ApplyTheme(AppTheme)` → `MainWindow.ApplyTheme`（设 `RootGrid.RequestedTheme`），
  设置存于 `Global.Settings.Theme`（设置页已有 外观 Choice：跟随系统/浅色/深色）。
- 文案机制：英文即 key（`Translate` 找不到就返回原文）；中文靠 `Ui.T("English", "中文")` 的 inline fallback；
  词典文件只给 zh-TW/ar/ja-JP/ru/fa-IR 做内嵌资源。**结论：新文案不需要改任何词典文件**，
  用 `Ui.T("English", "中文")` / `{h:Tr}` 写英文 key 即可，其他语言自动 fallback 到英文。
- 界面分布：场景页是唯一完整 XAML 页；节点/模式/连接/下载/日志/设置/关于页的界面全在
  `Pages/*.xaml.cs` 里手写，共用助手 `Helpers/Ui.cs`（`Text/Card/Pill/Row/Stack/Body/Header/Categories`）——
  **改 `App.xaml` 样式 + `Ui.cs` 助手等于全局换肤，改动最集中、风险最小**。
- `ModeEditor` 是 `UserControl`，由 `ModesPage.xaml.cs:460` 以 `Content = new ModeEditor(...)` 整体替换页面内容；
  它的 `Close(bool)` 优先调 `_onClose`，无 `_onClose` 时才 `Navigate("Modes")`——滑出式面板只需传 `_onClose`，不用动它内部逻辑。
- 电源按钮样式：`ScenesPage.xaml.cs:144 PowerButtonStyle`，运行中返回 `AccentButtonStyle`，否则 `DefaultButtonStyle`。
- 进度条：`DownloadsPage.xaml.cs:822 ProgressView()`，`ProgressBar { Width=165, Height=5 }`。
- 节点行：`NodesPage.xaml.cs:368 CreateNodeRowGrid`（Name/Core/Latency 三列），行在约 1037 行处装配进 `_nodeRows`。
- 连接页已有右侧检查器抽屉：`ConnectionsPage.xaml.cs:285 _inspectorCard`（`Border`）+ `_inspectorScroll` 等，只需换肤。
- 托盘右键菜单是原生 Win32 菜单（`Services/Tray.cs` + `TrayMenuPresentation.cs`），**不在本次改动范围**（只改 `TrayFlyout.xaml` 浮窗 + `SceneTile.xaml`）。
- `Netch.Core` / `Redirector` / `RouteHelper` / `Tests` 与界面无关，**一律不动**。

## 1. 设计 Tokens（新 UI 的唯一事实来源）

| Token | 深色 Dark | 浅色 Light |
|---|---|---|
| 页面底 `NetchPageBackground` | `#0B1220` | `#F4F7FB` |
| 卡片面 `NetchSurface` / `CardBackgroundFillColorDefaultBrush` | `#151D2E` | `#FFFFFF` |
| 描边 `NetchStroke` / `ControlStrokeColorDefaultBrush` | `#26314A` | `#E2E8F0` |
| 主文字 `TextFillColorPrimaryBrush` | `#E8EEF7` | `#16202E` |
| 次文字 `TextFillColorSecondaryBrush` | `#8A97AD` | `#5B6B82` |
| 第三级文字 `TextFillColorTertiaryBrush` | `#66748C` | `#8494A9` |
| 控件底 `ControlFillColorDefaultBrush` | `#1A2438` | `#FFFFFF` |
| 控件底 2 `ControlFillColorSecondaryBrush` | `#151D2E` | `#F1F5F9` |
| 控件底 3 `ControlFillColorTertiaryBrush` | `#111A2C` | `#E8EEF2` |
| 强调渐变 `NetchAccentGradient`（横） | `#22D3EE → #8B5CF6` | 同左 |
| 强调渐变（竖）`NetchAccentGradientVertical` | `#22D3EE → #8B5CF6` | 同左 |
| 系统强调色 `SystemAccentColor` | `#22D3EE` | `#22D3EE` |
| 强调按钮底 `AccentFillColorDefaultBrush` | `#0EA5C9`（深青，保证白字可读） | `#0891B2` |
| 强调文字 `AccentTextFillColorPrimaryBrush` | `#67E8F9` | `#0E7490` |
| 外壳渐变 `NetchShellFill` | `#0B1220 → #0D1526 → #0F1930` | `#F4F7FB → #F8FAFC → #EFF3F8` |
| 信息 tint `NetchUpdateFill` / 描边 | `#12263F` / `#1E3A5F` | `#E0F2FE` / `#BFE3F5` |
| 成功 tint `NetchSuccessFill` / 描边 | `#0F2B1E` / `#1D4D33` | `#DCFCE7` / `#BBF7D0` |
| 修改 tint `NetchModifiedFill` / 描边 | `#331A24` / `#572839` | `#FDE7E9` / `#F8C6CB` |
| 警告 tint `NetchWarningFill` / 描边 | `#33270F` / `#57451A` | `#FFF4CE` / `#F0DCA8` |
| 圆角 | 卡片 16 / 按钮 10（`ControlCornerRadius`）/ 浮层 12（`OverlayCornerRadius`）/ 胶囊 10 | 同左 |
| 间距 | 页边距 `24,20,24,20`；`Stack/Row` 间距 12；`Body` 行距 14；卡片内边距 16 | 同左 |
| 行高 | 列表行 40 / 日志行 28 | 同左 |

使用原则：渐变只用于高亮、开关、运行状态描边、导航指示条、电源按钮运行态，**不要满屏用**；
状态色（成功/警告/错误）继续用系统 `SystemFillColorSuccess/Caution/CriticalBrush`，不要自造。
`HighContrast` 字典**原样不动**（无障碍）。

## 2. `Netch.App/App.xaml` —— 替换 Light/Dark 两套字典 + 样式数值

把现有的 `ThemeDictionaries` 里 `Light`、`Dark` 两个字典**整体替换**为下面两块（key 全部保留原名，
只改值，并新增渐变与覆盖的系统画笔；`HighContrast` 不动）：

```xml
<ResourceDictionary x:Key="Light">
    <Color x:Key="SystemAccentColor">#22D3EE</Color>
    <SolidColorBrush x:Key="AccentFillColorDefaultBrush" Color="#0891B2" />
    <SolidColorBrush x:Key="AccentTextFillColorPrimaryBrush" Color="#0E7490" />
    <SolidColorBrush x:Key="TextFillColorPrimaryBrush" Color="#16202E" />
    <SolidColorBrush x:Key="TextFillColorSecondaryBrush" Color="#5B6B82" />
    <SolidColorBrush x:Key="TextFillColorTertiaryBrush" Color="#8494A9" />
    <SolidColorBrush x:Key="ControlFillColorDefaultBrush" Color="#FFFFFF" />
    <SolidColorBrush x:Key="ControlFillColorSecondaryBrush" Color="#F1F5F9" />
    <SolidColorBrush x:Key="ControlFillColorTertiaryBrush" Color="#E8EEF2" />
    <SolidColorBrush x:Key="ControlStrokeColorDefaultBrush" Color="#E2E8F0" />
    <SolidColorBrush x:Key="CardBackgroundFillColorDefaultBrush" Color="#FFFFFF" />
    <CornerRadius x:Key="ControlCornerRadius">10</CornerRadius>
    <CornerRadius x:Key="OverlayCornerRadius">12</CornerRadius>

    <SolidColorBrush x:Key="NetchUpdateFill" Color="#E0F2FE" />
    <SolidColorBrush x:Key="NetchSuccessFill" Color="#DCFCE7" />
    <SolidColorBrush x:Key="NetchModifiedFill" Color="#FDE7E9" />
    <SolidColorBrush x:Key="NetchInfoStroke" Color="#BFE3F5" />
    <SolidColorBrush x:Key="NetchWarningFill" Color="#FFF4CE" />
    <SolidColorBrush x:Key="NetchWarningStroke" Color="#F0DCA8" />
    <SolidColorBrush x:Key="TrayMenuBackground" Color="#F6F6F6" />
    <SolidColorBrush x:Key="TrayMenuForeground" Color="#1B1B1B" />
    <SolidColorBrush x:Key="TrayMenuSecondary" Color="#616161" />
    <SolidColorBrush x:Key="TrayMenuSelection" Color="#EBEBEB" />
    <SolidColorBrush x:Key="TrayMenuAccent" Color="#0891B2" />
    <SolidColorBrush x:Key="NetchPageBackground" Color="#F4F7FB" />
    <SolidColorBrush x:Key="NetchSurface" Color="#FFFFFF" />
    <SolidColorBrush x:Key="NetchStroke" Color="#E2E8F0" />
    <LinearGradientBrush x:Key="NetchShellFill" StartPoint="0,0" EndPoint="1,1">
        <GradientStop Offset="0" Color="#F4F7FB" />
        <GradientStop Offset="0.6" Color="#F8FAFC" />
        <GradientStop Offset="1" Color="#EFF3F8" />
    </LinearGradientBrush>
</ResourceDictionary>
<ResourceDictionary x:Key="Dark">
    <Color x:Key="SystemAccentColor">#22D3EE</Color>
    <SolidColorBrush x:Key="AccentFillColorDefaultBrush" Color="#0EA5C9" />
    <SolidColorBrush x:Key="AccentTextFillColorPrimaryBrush" Color="#67E8F9" />
    <SolidColorBrush x:Key="TextFillColorPrimaryBrush" Color="#E8EEF7" />
    <SolidColorBrush x:Key="TextFillColorSecondaryBrush" Color="#8A97AD" />
    <SolidColorBrush x:Key="TextFillColorTertiaryBrush" Color="#66748C" />
    <SolidColorBrush x:Key="ControlFillColorDefaultBrush" Color="#1A2438" />
    <SolidColorBrush x:Key="ControlFillColorSecondaryBrush" Color="#151D2E" />
    <SolidColorBrush x:Key="ControlFillColorTertiaryBrush" Color="#111A2C" />
    <SolidColorBrush x:Key="ControlStrokeColorDefaultBrush" Color="#26314A" />
    <SolidColorBrush x:Key="CardBackgroundFillColorDefaultBrush" Color="#151D2E" />
    <CornerRadius x:Key="ControlCornerRadius">10</CornerRadius>
    <CornerRadius x:Key="OverlayCornerRadius">12</CornerRadius>

    <SolidColorBrush x:Key="NetchUpdateFill" Color="#12263F" />
    <SolidColorBrush x:Key="NetchSuccessFill" Color="#0F2B1E" />
    <SolidColorBrush x:Key="NetchModifiedFill" Color="#331A24" />
    <SolidColorBrush x:Key="NetchInfoStroke" Color="#1E3A5F" />
    <SolidColorBrush x:Key="NetchWarningFill" Color="#33270F" />
    <SolidColorBrush x:Key="NetchWarningStroke" Color="#57451A" />
    <SolidColorBrush x:Key="TrayMenuBackground" Color="#2C2C2C" />
    <SolidColorBrush x:Key="TrayMenuForeground" Color="#FFFFFF" />
    <SolidColorBrush x:Key="TrayMenuSecondary" Color="#C5C5C5" />
    <SolidColorBrush x:Key="TrayMenuSelection" Color="#393939" />
    <SolidColorBrush x:Key="TrayMenuAccent" Color="#22D3EE" />
    <SolidColorBrush x:Key="NetchPageBackground" Color="#0B1220" />
    <SolidColorBrush x:Key="NetchSurface" Color="#151D2E" />
    <SolidColorBrush x:Key="NetchStroke" Color="#26314A" />
    <LinearGradientBrush x:Key="NetchShellFill" StartPoint="0,0" EndPoint="1,1">
        <GradientStop Offset="0" Color="#0B1220" />
        <GradientStop Offset="0.55" Color="#0D1526" />
        <GradientStop Offset="1" Color="#0F1930" />
    </LinearGradientBrush>
</ResourceDictionary>
```

在 `ThemeDictionaries` 之后（`NetchShellFallback` 之前）新增以下资源（`HighContrast` 下不生效，不用加）：

```xml
<!-- 强调渐变：只用于高亮 / 开关 / 运行态描边 / 导航指示条 -->
<LinearGradientBrush x:Key="NetchAccentGradient" StartPoint="0,0" EndPoint="1,0">
    <GradientStop Offset="0" Color="#22D3EE" />
    <GradientStop Offset="1" Color="#8B5CF6" />
</LinearGradientBrush>
<LinearGradientBrush x:Key="NetchAccentGradientVertical" StartPoint="0,0" EndPoint="0,1">
    <GradientStop Offset="0" Color="#22D3EE" />
    <GradientStop Offset="1" Color="#8B5CF6" />
</LinearGradientBrush>
<ThemeShadow x:Key="NetchCardShadow" />
```

样式数值改动（只改 Setter 值，不改结构；未列出的样式不动）：

| 样式 | 改动 |
|---|---|
| `PageMargin` | `20,17,19,16` → `24,20,24,20` |
| `NetchCard` | `CornerRadius` 8 → 16；加 `Shadow={ThemeResource NetchCardShadow}` 与 `Translation="0,0,8"`（见注意） |
| `NetchPill` | `CornerRadius` 5 → 10 |
| `NetchCompactRow` | `MinHeight` 33 → 40；`Padding` `12,3` → `14,6` |
| `NetchLogItem` | `MinHeight` 22 → 28；`Padding` `10,2` → `12,4` |
| `NetchRowIndicator` | `Background` `{ThemeResource AccentFillColorDefaultBrush}` → `{ThemeResource NetchAccentGradientVertical}`（宽改 `Ui.cs` 里 3 → 4） |
| `NetchStep` / `NetchStepCurrent` / `NetchStepDone` | `CornerRadius` 12 → 16；`NetchStepCurrent.Background` → `{ThemeResource NetchAccentGradient}` |
| `NetchWizardOptionCard` | `CornerRadius` 8 → 16；`Padding` `12,10` → `16,14` |
| `NetchWizardOptionCardActive` | `BorderBrush` → `{ThemeResource NetchAccentGradient}`；`Padding` `11.5,9.5` → `15.5,13.5` |
| `NetchWizardPreviewCard` | `BorderBrush` → `{ThemeResource NetchAccentGradient}`；`CornerRadius`（继承 NetchCard）自动 16 |
| `NetchWizardPreviewBadge` | `CornerRadius` 8 → 12 |
| `NetchWizardStatusStrip` / `NetchWizardToggleCard` | `CornerRadius` 6 → 10 |
| `NetchWizardChip` | `CornerRadius` 12 → 14 |
| `NetchWarningStrip` / `NetchUpdateNotice` | `CornerRadius` 7 → 12 |
| `NetchSettingRowButton` | `CornerRadius` 6 → 10；`MinHeight` 42 → 48 |

新增样式（放在 `NetchCard` 附近）：

```xml
<!-- 运行态电源按钮：渐变底，白字 -->
<Style x:Key="NetchPowerButtonActive" TargetType="Button" BasedOn="{StaticResource AccentButtonStyle}">
    <Setter Property="Background" Value="{ThemeResource NetchAccentGradient}" />
    <Setter Property="Foreground" Value="#FFFFFF" />
</Style>
```

注意：
- `ThemeShadow` 在 `Style` 里设 `Shadow` + `Translation` 在 WinUI 3 是合法写法，但阴影是否渲染出来
  取决于宿主（`ItemsView` 内卡片等）；**如果某处阴影不显示，只删该处的 `Shadow`/`Translation` 两个 Setter，描边和圆角不受影响**。
- 系统画笔覆盖（`TextFillColor*`、`ControlFillColor*`、`SystemAccentColor` 等）写在应用级
  `ThemeDictionaries` 里会覆盖框架默认值，只影响本应用；`HighContrast` 字典不动，无障碍主题不受影响。
- `NetchWizardNodeTemplate` 里的延迟着色（绿/黄/红）保持原样，不要动。

## 3. `Netch.App/Helpers/Ui.cs` —— 间距与对话框圆角（5 处）

| 位置 | 改动 |
|---|---|
| `Stack` / `Row`（经 `Panel`） | `Spacing` 9 → 12 |
| `Body` | `RowSpacing` 11 → 14 |
| `Card(child, padding = 12)` | 默认 `padding` 12 → 16 |
| `Pill` | `Padding` `(7,1,7,1)` → `(10,2,10,2)` |
| `RowIndicator(double height)` | `Width` 3 → 4（样式里的渐变见第 2 节） |
| `Header` | 标题字号 24 → 26（`Text(title, 24, ...)` → `Text(title, 26, ...)`） |
| `ShowAsync`（建 `ContentDialog` 处） | 加一行 `dialog.CornerRadius = new CornerRadius(16);`，所有经 `ShowAsync` 的对话框（节点编辑、规则编辑、订阅、分享链接等）一次全改 |

其他方法不动。`T` / `TF` 的文案机制不动。

## 4. `Netch.App/MainWindow.xaml` + `MainWindow.xaml.cs` —— 导航与标题栏主题切换

XAML 改动：
- `NavigationView`：`OpenPaneLength` 132 → 148；全部 `NavigationViewItem` 的 `Height` 41.3 → 48，
  `Margin` `3,0` → `6,2`（设置项 `3,0,3,4` → `6,2,6,6`）。
- `ContentFrame`：`CornerRadius` `8,0,0,0` → `16,0,0,0`。
- 标题栏：把 `AppTitleBar` 的 `StackPanel` 改成左右两栏的 `Grid`（左：原图标 + "Netch"；
  右：新增主题切换按钮 `x:Name="ThemeToggleButton"`，`Width/Height` 32，`CornerRadius` 10，
  内容为 `FontIcon`（太阳/月亮字形，见 `Helpers/Icons.cs` 里已有的图标常量；若无太阳/月亮常量，
  用 `Glyph="&#xE706;"`（太阳）/`&#xE708;`（月亮）并在构建后核对字形），
  `ToolTip` 用现有词条 `{h:Tr Text=Appearance}`（即“外观”，不用新增文案），
  `Click="ThemeToggleButton_Click"`。
- 导航当前项左侧渐变指示条：**首选**给 `NavigationViewItem` 做一次模板复刻——从 Windows App SDK 2.7 的
  `generic.xaml` 复制默认 `NavigationViewItem` 模板，只改其中选择指示矩形的 `Fill` 为
  `{ThemeResource NetchAccentGradientVertical}`、宽 4、`CornerRadius` 2，其余原样；
  新模板命名 `NetchNavItemStyle`，在 8 个 `NavigationViewItem` 上各加 `Style="{StaticResource NetchNavItemStyle}"`。
  **若复刻模板工作量过大，退路**：不做模板复刻，保留内置指示条（它跟随 `SystemAccentColor`，已是青色 `#22D3EE`），
  只把指示条颜色接受为纯色青——效果接近，视觉上只有渐变与纯色的差别。

`MainWindow.xaml.cs` 改动（只加一个事件处理，不动现有逻辑）：
```csharp
private void ThemeToggleButton_Click(object sender, RoutedEventArgs e)
{
    // 在深色/浅色之间切换；跟随系统时按当前实际主题落到明确的一档
    var next = RootGrid.ActualTheme == ElementTheme.Dark ? AppTheme.Light : AppTheme.Dark;
    Global.Settings.Theme = next;
    App.ApplyTheme(next);   // 走现有下发路径，同时刷新托盘与向导
    UpdateThemeToggleGlyph(next);
}
```
- 另加 `UpdateThemeToggleGlyph(AppTheme)`：深色时显示太阳图标（点按切到浅色），浅色时显示月亮图标；
  在窗口构造末尾与 `RootGrid.ActualThemeChanged` 里各调一次（后者与现有 `UpdateCaptionButtons` 并列）。
- 设置保存调用：以设置页“外观” Choice 变化时用的同一个保存调用为准（见 `SettingsPage.xaml.cs` 约 91 行附近），
  不要另发明保存方式；若设置页是即时保存，`Global.Settings.Theme = next;` 后直接调它。

## 5. `Netch.App/Pages/ScenesPage.xaml` + `ScenesPage.xaml.cs` + `Controls/SceneTile.xaml`

`ScenesPage.xaml`：
- 顶部状态卡 Grid：`Padding` `16,14` → `20,18`，`CornerRadius` 8 → 16，`ColumnSpacing` 16 → 20。
- 电源按钮：`Width/Height` 66 → 72，`CornerRadius` 33 → 36。
- 延迟曲线 `Sparkline`：`Stroke` `{ThemeResource AccentFillColorDefaultBrush}` → `{ThemeResource NetchAccentGradient}`；
  `Width` 94 → 110（曲线更舒展）。
- 统计数字 `StatValueStyle`：`FontSize` 15 → 16。
- 场景标题行与卡片墙间距：`Margin` `0,12,0,0` → `0,16,0,0`；`ItemsView` 的 `UniformGridLayout`
  `MinColumnSpacing` 10 → 14，`MinRowSpacing` 11 → 14，`MinItemHeight` 127 → 136。
- 场景卡片（`SceneTemplate` 内 Grid）：`MinHeight` 126 → 136，`Padding` `12,10` → `16,14`，
  `CornerRadius` 8 → 16；图标块 `28×28` → `32×32`，`CornerRadius` 6 → 10；
  四种模式徽章 Border 的 `CornerRadius` 4 → 8；运行态描边 Border：
  `BorderBrush` `{ThemeResource AccentFillColorDefaultBrush}` → `{ThemeResource NetchAccentGradient}`，
  `BorderThickness` 2 不变，`CornerRadius` 8 → 16，`Margin` `-12,-10` → `-16,-14`（跟随新内边距）。
- 空状态：图标 `71×71` → `80×80`，`CornerRadius` 18 → 24；按钮间距 `Spacing` 9.5 → 12。

`ScenesPage.xaml.cs`（1 处）：
```csharp
public Style PowerButtonStyle(State state) =>
    (Style)Application.Current.Resources[state is State.Started or State.Starting ? "NetchPowerButtonActive" : "DefaultButtonStyle"];
```
（只把运行态返回的样式 key 从 `AccentButtonStyle` 换成第 2 节新增的 `NetchPowerButtonActive`。）

`Controls/SceneTile.xaml`（托盘小方块，浮窗共用）：
- `Root` Grid：`Height` 54 → 56，`Padding` `9,8` → `12,10`，`CornerRadius` 6 → 10。
- `Active` 视觉状态：`Root.Background` `{ThemeResource AccentFillColorDefaultBrush}` →
  `{ThemeResource NetchAccentGradient}`（文字保持 `TextOnAccent*`，不用改）。

## 6. `Netch.App/Pages/NodesPage.xaml.cs` —— 延迟条

锚点：`CreateNodeRowGrid`（约 368 行）、表头 `BuildNodeHeaderStrip`（约 380 行）、行装配（约 1037 行）。
- 表头行：各列标题字号不变，在表头 Grid 下加一条 1px 分隔线（`Border`，`Background={ThemeResource NetchStroke}`，
  `Height=1`，`Margin="0,10,0,0"`），表头与首行之间留出 10px。
- 延迟格：在延迟 `TextBlock` 所在列格内改成垂直 `StackPanel`（`Spacing` 4）：上面是原延迟文字（着色逻辑不动，
  快绿/慢黄/超时红），下面加一条延迟条——外层 `Border`（`Width=64`，`Height=4`，`CornerRadius=2`，
  `Background={ThemeResource NetchStroke}`），内层 `Border`（`Height=4`，`CornerRadius=2`，
  `Width = 64 * clamp(latencyMs / 300, 0.06, 1)`，`Background` 按现有快/慢/超时三档取
  `SystemFillColorSuccessBrush` / `SystemFillColorCautionBrush` / `SystemFillColorCriticalBrush`，
  与文字着色共用同一档位判断，不要另写阈值；测速中（Pending）时内层宽度 12 并用次文字色）。
- 分组/协议徽章：走全局 `NetchPill`（圆角已改为 10），不用逐个改。
- 左侧订阅分组 `ListView`：行高跟随全局 `NetchCompactRow`（40px），不用逐个改。

## 7. `Netch.App/Pages/ModesPage.xaml.cs` + `Pages/ModeEditor.cs` —— 滑出式模式编辑器

现状：`ModesPage.xaml.cs:460` 以 `Content = new ModeEditor(type, mode, saved => ReturnToList(saved), template)`
整体替换页面内容。改成右侧滑出面板，`ModeEditor` 本人一行逻辑都不动：

- `ModesPage` 根布局改成 `Grid`：左列放现有列表内容（原 `Content`），右列叠加一个抽屉
  `x:Name="EditorDrawer"`：`Width=480`，`HorizontalAlignment="Right"`，`Background={ThemeResource NetchSurface}`，
  `BorderBrush={ThemeResource NetchStroke}`，`BorderThickness="1,0,0,0"`，
  `CornerRadius="16,0,0,16"`，`Visibility="Collapsed"`，初始 `Translation="480,0,0"`，
  内含 `ContentControl x:Name="EditorHost"` + 顶部一个关闭按钮（`Glyph` ✕，`Click` → 关闭抽屉）。
- 打开编辑器时：把原来 `Content = new ModeEditor(...)` 改成
  `EditorHost.Content = new ModeEditor(type, mode, saved => CloseEditor(saved), template);`
  然后 `EditorDrawer.Visibility = Visible`，播放 220ms 的 `Storyboard`：
  `Translation.X 480 → 0` + `Opacity 0 → 1`（`DoubleAnimation`，`EasingFunction` 用 `CubicEaseOut`）。
- `CloseEditor(bool saved)`：反向播放动画（`Translation.X 0 → 480` + 淡出），动画结束后再
  `EditorDrawer.Visibility = Collapsed`、`EditorHost.Content = null`，最后调原有的 `ReturnToList(saved)`。
- `ModeEditor` 内部的 `Close(bool)` 已优先调 `_onClose`，所以抽屉关闭路径天然走通；
  只有 `_onClose == null` 时它才 `Navigate("Modes")`——新宿主永远传 `_onClose`，该分支走不到。
- 可选项：`ModeEditor` 构造加可选参数 `bool compact = false`；`compact` 为真时 `UiPage()` 返回的
  `Ui.Page(layout)` 改用 `Margin="16"`（抽屉只有 480px 宽，24px 页边距偏大）；`ModesPage` 传 `compact: true`。
  不做这项也不影响功能，只是抽屉内留白稍大。
- 模式列表本身（增删规则按钮、分组）不动；规则编辑仍走 `Ui.ShowAsync` 对话框（圆角已在第 3 节全局改为 16）。

## 8. 其余页面（只换肤，不动结构与逻辑）

| 页面 | 改动 |
|---|---|
| 连接页 `ConnectionsPage.xaml.cs` | 检查器抽屉 `_inspectorCard`（约 286 行）：`Style` 显式设为 `{StaticResource NetchCard}`（圆角自动 16），`Padding` 12 → 16，标题字号 15 → 16；顶部热规则横幅走全局 `NetchWarningStrip`（圆角已改为 12）；连接行高跟随 `NetchCompactRow`（40px）；其余不动 |
| 下载页 `DownloadsPage.xaml.cs` | `ProgressView()`（约 822 行）：`ProgressBar` `Width` 165 → 200，`Height` 5 → 6（填充色跟随 `SystemAccentColor` 自动变青，不用改）；核心/组件卡片走全局 `NetchCard`（圆角 16）；其余不动 |
| 日志页 `LogsPage.xaml.cs` | 过滤器行（搜索框 + 来源/级别下拉）间距跟随全局 `Row`（12）；日志行跟随 `NetchLogItem`（28px）；级别着色不动 |
| 设置页 `SettingsPage.xaml.cs` | 左侧五分类（常规/网络/内核/更新与下载/维护）行高跟随 `NetchCompactRow`（40px）；设置分组卡片走全局 `NetchCard`；`NetchSettingRowButton` 圆角/高度已在第 2 节改好；主题 Choice（跟随系统/浅色/深色）不动，标题栏切换按钮与它写同一个设置（见第 4 节） |
| 关于页 `AboutPage.xaml.cs` | 版本卡片与链接行包进 `NetchCard`（圆角 16）；版本号、GPL-3.0、许可证链接、GitHub / Telegram 群组链接文案与地址一字不动 |
| 托盘浮窗 `TrayFlyout.xaml` | 根 Grid `Padding` `14,14,14,12` → `18,18,18,14`，`RowSpacing` 10 → 12；断开按钮 `CornerRadius` 14 → 10；速率行 `Spacing` 4 → 6；场景小方块走 `SceneTile.xaml`（第 5 节已改）；其余不动 |
| 首次向导 `WelcomeWindow.cs` | 不改代码：步骤圆点与选项卡片全部走第 2 节的 `NetchStep*` / `NetchWizardOptionCard*` 样式（当前步骤圆点自动变渐变、选项卡片自动变 16 圆角）；只确认 `ShowStep()` 里引用的样式 key 名字不变 |
| 新建场景对话框 `Dialogs/SceneEditorDialog.xaml` | `ContentDialog` 加 `CornerRadius="16"`；本地 `SceneFieldLabel` 样式不动（次文字色已由系统画笔覆盖自动变 `#8A97AD`）；其余样式 key 不变 |
| 节点编辑 `Dialogs/NodeEditor.cs` | 不改代码：全部弹窗走 `Ui.ShowAsync`（圆角已在第 3 节全局改为 16）；二维码、分享链接等内容不动 |
| 依赖缺失弹窗 `Dialogs/DependencyDialog.cs` | 同上，不改代码 |

## 9. 无法确认的事项（因为用户禁止编译，必须如实列出）

1. 全部 XAML 的语法与 `{ThemeResource}` / `{StaticResource}` 引用是否闭合——只靠人工对过 key 名，未编译验证。
   重点复核：新增的 `NetchAccentGradient` / `NetchAccentGradientVertical` / `NetchCardShadow` /
   `NetchPowerButtonActive` 四个 key 是否只在有这些资源的作用域内被引用（都在 `App.xaml` 应用级，无作用域问题）。
2. `ThemeShadow` + `Translation` 在 `NetchCard` 样式里是否渲染（见第 2 节注意；不渲染就删两个 Setter）。
3. `NavigationViewItem` 模板复刻（第 4 节首选方案）是否与 Windows App SDK 2.7 的默认模板结构一致——
   必须对照 SDK 的 `generic.xaml` 逐项核对；对不上就用退路（保留内置指示条，纯色青）。
4. 标题栏主题切换按钮的字形（太阳/月亮）与 `Global.Settings.Theme` 的保存调用——已给出锚点
   （`Helpers/Icons.cs`、设置页约 91 行），但未经代码确认。
5. 滑出式模式编辑器（第 7 节）的 220ms 位移动画在 `Translation` 上的写法是否符合 WinUI 3 的
   `Storyboard` 目标属性路径（`"(UIElement.Translation).X"`），以及抽屉 `Translation` 初始值与动画的配合。
6. 视觉效果本身（深色底 `#0B1220` + 渐变是否协调、留白是否过大）——只能在真机上看原型对照。

## 10. 如何应用与推送（给执行人）

1. 分支：从 `boywhyux/netch` 的 `v2`（`b718226`）新建分支 `ui-redesign`，**不要推 `main`，不要开 PR**。
2. 应用顺序：`App.xaml`（第 2 节）→ `Ui.cs`（第 3 节）→ `MainWindow`（第 4 节）→ 场景页与 `SceneTile`
   （第 5 节）→ 节点页延迟条（第 6 节）→ 模式页滑出抽屉（第 7 节）→ 其余页面（第 8 节）。
   每改完一个文件先在编辑器里过一遍 XAML/C# 括号与引用闭合。
3. 推送方式（二选一）：
   - **A. 浏览器路线（推荐，本 workspace 的惯用做法）**：用已保存的 GitHub 登录（boywhyux），
     在 GitHub 网页上从 `v2` 新建分支 `ui-redesign`，逐个文件用网页编辑器改（小改动）或上传替换（`App.xaml` 这种大改动），
     提交信息写 `Redesign UI: dark-first theme with cyan-to-violet accent`；
     改完后分支地址即 `https://github.com/boywhyux/netch/tree/ui-redesign`。
   - **B. 本地路线（需用户另行授权）**：本地克隆在 `~/workspace/netch-ui`（已存在，v2 @ b718226，
     未改动；**不要在里面构建或运行任何东西，除非用户明确同意**），在里面建分支、改文件、再用
     `git push origin ui-redesign` 推送——推送需要 GitHub 凭据（本机 `gh` 未登录，需另行解决凭据）。
4. 验：推送后在 Windows 上拉 `ui-redesign` 分支构建一次，看深色/浅色切换、各页面、托盘浮窗、向导是否正常；
   构建验证不在本次任务范围内（用户禁止编译）。

## 11. 本次未动清单（核对用）

- 未动：`Netch.Core`、`Redirector`、`RouteHelper`、`Tests`、`App.xaml.cs`、`ViewModels/*` 的逻辑、
  全部功能代码（只动呈现）、词典文件（不需要，见第 0 节）、托盘 Win32 右键菜单。
- 未做：编译、构建、运行、push、`main` 分支、PR、发布 Release。
- 本地克隆 `~/workspace/netch-ui`：原样保留，未改动；`/tmp/netch_src/` 只有只读拉取的源文件副本，可删。
