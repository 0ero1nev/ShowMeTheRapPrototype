# 本地歌曲封面生成器

第一阶段：歌曲数据 → 有限标签 → 加权素材池 → 构图 → Chaos → RenderTexture → 512×512 PNG。
不调用在线图片 API；关键词映射是本地规则，不做歌词语义推理。

## 游戏接入

- 混音保存时生成预览；首次发布用发布时的任务路线和评分生成最终封面，之后固定。
- `MusicFileData.albumCover` 保存 seed、标签、全部图层的素材 ID/位置/尺寸/角度/透明度、后处理和继承来源。
- PNG 放在 `Application.persistentDataPath/music_library/covers/`，配方随 `library.json` 保存。
- 发布结果、UNDERGO BBS、发布选歌列表、作品库、混音槽位/结果/拖动预览复用同一歌曲封面。
- 老歌曲没有配方时自动补齐。Unity 热重载产生的空封面对象也会升级。PNG 丢失或无法解码时按原配方重建。
- 已发布配方不会因重新打开页面或再次提交而改变。新混音从有效父本中按 seed 选择一张视觉主来源，保留主体素材、配色和构图；主体的位置、大小与角度按 80% 原值 + 20% 新值轻微变化，保留朝向和透明度。
- 两张或更多有效父本时，背景从另一张来源继承，确保不只像其中一张；只有一个父本时背景按 `inheritanceChance`（默认 80%）继承。纹理同样按该概率继承；装饰物、符号、标题与效果仍根据新混音生成。因此这不是整张复制，也不是对两张 PNG 做透明度叠加。
- 生成子代前会先补齐尚无封面的旧 FullMix 来源及其上游配方，无需先打开父本封面。缺失来源、重复引用和循环关系不会阻断生成。已保存配方仍固定，父本删除后子代无需依赖父本即可渲染。
- 封面错误只回退到原图标，不阻断歌曲、奖励或剧情。联系人分享界面暂未扩展。

## 数据与素材

运行时配置：`Assets/Resources/AlbumCovers/catalog.json`。
创作源：`Tools/AlbumCovers/build_catalog.py`；执行 `python3 Tools/AlbumCovers/build_catalog.py` 重新生成 JSON。

当前素材数：12 背景、15 主体、24 物件、16 符号、24 meme、10 纹理、8 图形。另有 8 构图、5 调色板、14 后处理类型。

两张 atlas 直接来自用户提供的参考图；通过坐标截取与边缘黑底去除使用，并非重新创作的独立原创素材。Meme 池选用通用动物、物件、错误提示等，未选择 Pepe、Doge、名人脸或浏览器商标。正式商用前仍需确认参考图中素材的授权，或替换为已授权/原创素材。

`assets` 每项包含稳定的 `id`、`category`、Resources 路径（不带扩展名）、左上角原点的像素裁切范围、`cutout`、基础 `weight`、匹配 `tags`。Atlas 必须可读、无压缩、Point 过滤；Editor importer 自动设置这些属性。

扩充新素材时增加图片和配置项即可。`tagRules` 控制关键词标签，`tagBoost` 控制匹配权重，`compositions` 控制摆放区域，`chaosBands` 控制数量/旋转/拉伸/后处理，`effectRules` 控制风格相关效果。UI 不选择具体素材。

| Chaos | Meme 概率 |
| --- | --- |
| <40 | 0% |
| 40–49 | 5% |
| 50–59 | 15% |
| 60–69 | 30% |
| 70–79 | 50% |
| 80–89 | 75% |
| ≥90 | 100%（5–10 个额外元素） |

低 Chaos 主要使用中心、左侧、简约构图；高 Chaos 提高拼贴/桌面杂乱构图权重，允许重复、越界和比例错误。所有随机操作使用专用 PRNG，不影响游戏 `UnityEngine.Random`。

## 当前边界

- 图中文字使用配置内的本地 5×7 ASCII 像素字体。中文歌名仍完整保留在歌曲数据和游戏 UI；封面上的小字回退到 `UNTITLED_nn`。文字不是每张必有。
- JPEG 效果是确定性的块状/色彩量化模拟，不运行有损 JPEG 编码器。
- 配方版本目前为 1。保持现有素材 ID、裁切区域、字体和后处理实现不变，才能在 PNG 丢失时还原旧封面；替换素材时应保留旧资源并新增版本/ID。已保存 PNG 优先复用，不承诺不同 GPU 上重新渲染的字节完全一致。
- 渲染在 Unity 主线程完成；首次生成有一次开销，随后使用最多 24 张封面的内存缓存。不要在每帧强制重新渲染。

## 验证

Unity 菜单：`Tools > Show Me The Rap > Tests > Album Covers`。
15 项检查覆盖素材有效性、确定性、标签、Chaos 阈值、单来源视觉锚点、双来源贡献、继承快照、无效父本回退、祖先配方补齐及循环保护、旧数据升级、路径边界、PNG 重载/缺失/损坏重建、RenderTexture 恢复和游戏桥接复用。

样张导出：`Tools > Show Me The Rap > Album Covers > Export QA Examples`。
输出到 `QA/evidence/album-covers/`，每张 PNG 附完整 JSON 配方；样例 Chaos 依次为 10、25、45、65、82、97。

继承对比：`Tools > Show Me The Rap > Album Covers > Export Inheritance Examples`。
输出到 `QA/evidence/album-covers/inheritance/`，包含两个父本、各自的单来源混音和两个双来源混音。已有歌曲不会自动换图，新的混音使用新的继承规则。
