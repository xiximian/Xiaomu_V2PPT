# 小木视频工具

把 PPT 讲解课视频自动切成幻灯片图片，再调用 OCR 识别文字，并导出为 PPT / PDF / Word。

当前版本：**v1.0.0**

## 功能

- **视频切片**：按时间间隔抽帧，对比差异自动保留换页画面
- **OCR 识别**：对接 PaddleOCR Jobs API（默认 PaddleOCR-VL-1.6）
- **合并 PPT / PDF**：将勾选或全部切片导出到视频同级目录
- **导出 Word**：按切片顺序导出识别结果；可选插入切片图
- **设置**：可配置切片间隔、差异阈值、API 密钥与网址、OCR 并发与 VL 可选参数

## 下载（免安装）

到 [Releases](https://github.com/xiximian/Xiaomu_V2PPT/releases) 下载单个 exe，双击即可运行（自带运行时，无需安装 .NET）：

- 正式版：`XiaomuVideo-v*-win-x64.exe`
- 滚动构建：`XiaomuVideo-latest-win-x64.exe`（来自 `main`）

首次启动可能稍慢：程序会把 OpenCV 等原生库解压到临时目录。

## 本地编译

需要 [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0)。

```bash
dotnet build XiaomuVideo_cli/src/XiaomuVideo.App/XiaomuVideo.App.csproj -c Release
dotnet run --project XiaomuVideo_cli/src/XiaomuVideo.App/XiaomuVideo.App.csproj -c Release
```

发布为**单个 exe**（免安装）：

```bash
dotnet publish XiaomuVideo_cli/src/XiaomuVideo.App/XiaomuVideo.App.csproj `
  -c Release -r win-x64 --self-contained true -o publish/XiaomuVideo
```

产物：`publish/XiaomuVideo/XiaomuVideo.exe`

## 工程结构

```
XiaomuVideo_cli/src/
  XiaomuVideo.sln
  XiaomuVideo.App/      # 入口、主窗口、DI
  XiaomuVideo.Core/     # Models / ViewModels / Services
  XiaomuVideo.Views/    # Avalonia 界面
```

技术栈：.NET 9、Avalonia 11.2.8、ReactiveUI、OpenCvSharp4、Open XML、PDFsharp。

## OCR 配置

在客户端「设置」中填写：

- API 网址（默认 `https://paddleocr.aistudio-app.com/api/v2/ocr/jobs`）
- API 密钥（Token）
- 模型名（默认 `PaddleOCR-VL-1.6`）

也可通过环境变量 `XIAOMU_OCR_TOKEN` 提供密钥。请勿把密钥提交进仓库。

## 输出约定

| 产物 | 路径 |
|------|------|
| 切片图 | `<视频目录>/slides/<视频名>/0001.jpg` |
| OCR 结果 | 同目录 `0001.json` |
| PPT / PDF / Word | 视频同级目录 |

## 自动打包

推送 `v*` 标签会触发 GitHub Actions，生成 Windows x64 **单文件 exe** 并发布到 Releases；推送 `main` 会更新 `latest` 预发布 exe。

## 许可证

仅供个人学习与使用。
