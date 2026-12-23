# 在自己的场景搭潮池

1. 保存新场景，保留自己的相机或 XR Origin，放一个朝下照的 Directional Light。多场景编辑时把水池所在场景设为活动场景。每个活动场景只启用一个 Tide Pool。
2. 从 Assets/DiatomDemo/TidePool 拖入 Water System.prefab。移动根节点到水面中心，保持水平、无旋转、缩放为 1。预制体不创建相机，不启用自动头显追踪。水面高度为根节点 Y 加上相对水位。
3. 快速试搭时，将水池放在原点，放一个位置 (0, -1.5, 0)、缩放 (12, 1, 12) 的 Cube 当池底。另放几块穿出水面的岩石。无需 Collider。
4. 选中 Water System，在 Tide Pool → 搭建与烘焙 设置范围边长、中心偏移和图层。打开 Scene 的 Gizmos 看青色框。保持水面匹配范围开启。用图层排除角色、临时道具和不参与采样的屋顶。多盏方向光时指定太阳，建议与场景主光一致。
5. 退出播放，点击「重新烘焙当前场景的高度和日照」，展开「预览烘焙数据」核对地形与遮挡，然后 Ctrl+S 保存场景。白色代表受光，黑色代表遮挡。移动地形后手动重烘，调潮位和颜色不用重烘。
6. 水面从相机深度读取水下物体，普通写深度的不透明材质也能接收焦散，不需要替换材质或加入 Receivers。单独的湿痕接法见下文。

## 从外部文件夹导入 FBX 和 SP 贴图

1. 退出播放，打开 Tools → Diatom → 导入 FBX 和 SP 贴图。选择外部源 FBX，检查窗口中每个材质槽和文件名。
2. 贴图和 FBX 放在同一目录。推荐使用 `$mesh_$textureset_BaseColor.png`、`$mesh_$textureset_Normal.png`、`$mesh_$textureset_MetallicSmoothness.png` 和 `$mesh_$textureset_AO.png`。Texture Set 名与 FBX 材质槽一致。单槽也可省略中间的材质名。每个模型一个目录更容易排查冲突。
3. BaseColor 与 MetallicSmoothness 必填，缺少 BaseColor 时也接受 AlbedoTransparency。Normal 和 AO 可省略。Normal 使用 OpenGL。金属图 R 存金属度，A 存 Glossiness。只有 RGB 时生成副本自动补常量光滑度，可在窗口调节，默认 0.35。真正的逐像素光滑度需要从 SP 导出带 Alpha 的 PNG。模板为不透明材质，忽略底色的透明度。
4. 点击「导入并定位 Prefab」，从 Project 窗口拖入场景。输出位置为 Assets/DiatomDemo/Models/TidalImports/模型名。工具为 FBX 副本重映射材质，用其创建 Prefab Variant。没有对应贴图集的其他材质槽保留原分配。
5. SP 重新导出后，选择相同源路径再导入。工具会更新导入目录的 FBX 及贴图副本，重连贴图，保留材质 Mask、WetGloss 和 Prefab 覆盖。请在源目录修改贴图，不要直接修改生成贴图。若源路径变动或已有同名资产冲突，工具会拒绝使用该目录。导入失败后可能留下部分副本，修正源文件再从同一路径重试。

## SP 贴图与可复用湿痕

在 Assets/DiatomDemo/TidePool 中复制 Tidal SP Lit.mat，给副本改名后拖给模型。也可以用 Shader 菜单 Diatom/Tidal SP Lit 创建新材质。用 UV0，导出时选 Unity Metallic 工作流。

| 材质槽位 | 贴图和导入设置 |
| --- | --- |
| BaseMap | Base Color，开启 sRGB |
| NormalMap | 切线空间法线，Texture Type 选 Normal map |
| MetallicGlossMap | R 金属度，A 光滑度，关闭 sRGB，保留 Alpha。单独的 Roughness 需反相后放进 A |
| OcclusionMap | AO 取 G 通道，可用灰度图，关闭 sRGB |
| Mask | 材质湿痕权重，0 关闭，1 全开 |
| WetGloss | 湿润时的目标光滑度，保留更光滑的原表面 |

已有风格化 Shader Graph 可复制一份，把 Tidal Wetness.shadersubgraph 拖进图中。把原本给 Fragment 的底色和光滑度接入 BaseColor 和 Smoothness，再把 WetColor 和 WetSmoothness 接回对应端口。Mask 可接顶点色或黑白贴图的单通道。WetMask 可作额外混合权重。Unlit 只接颜色，法线、金属度、AO、发光保留原有连接。普通 .shader 文件不能直接拖入 Sub Graph，可包含 TidalWetness.hlsl 并在片元调用 DiatomWet_float。

湿痕读取活动场景的 Tide Pool，在青色方框内随水位变化。使用世界位置、程序噪声和「岩石湿痕」参数，无需修改 Receivers。无活动水池时保持输入原色。只支持一个活动水池。模板适用于不透明表面，不会批量转换已有材质。

## 复制、改名和排查

- 在 Unity Project 面板复制场景后，副本先沿用原图。先打开副本重烘并保存，再独立调整。生成文件在 Bakes/<场景 GUID>/，改名保留 GUID。不要把场景烘焙引用 Apply 回公共预制体。
- 按钮变灰时看下方提示。没有命中网格时会保留上次结果。检查范围、图层、模型启用状态和材质。自动提醒可检查范围、图层、分辨率和光向，不能发现每一次模型移动。
- 目前按 MeshRenderer 的首个材质队列筛选，整张网格参与采样。透明、蒙皮、Terrain 和镂空纹理不适合直接采样，可用简化的不透明网格代替。多层结构只记录最上层。推荐先用 512 或 1024，2048 的采样数是 1024 的四倍。
- 桥下和拱洞请在水位处于开口内时烘焙。工具从水面向上检测顶棚的底面，命中后改从水面向下找池底。顶棚仍会遮阳。单面无底的屋顶可能无法识别。潮位跨到另一层开口时需再次烘焙。
- 水下 Blue Grotto 使用单独的烘焙入口。本工具仅处理水上潮池。

## Sun Court · 潮池白盒

打开 SunCourt.unity，选中 Sun Court。编辑状态拖动 Water Level，观察左侧石阶、右侧弧形矮墙以及中央碎石床。默认 0.04 m，建议另看 −0.69 m。播放时勾选 Cycle，按 Limits 和 Period 自动往复。单池共用一个水平面，没有独立蓄水和流量求解。

## 中文 Inspector 调色

选中 Sun Court，展开「水面碎光」「接触泡沫与浮点」「阴影与水色」。悬停字段名可查看英文。编辑模式可保存参数，播放时临时调整会随退出还原。

- 看石柱边缘调「水线宽度」和「破碎程度」。宽度按相机深度差计算，随视角变化。增加破碎程度会露出更多空隙。用「水面小白点」调池心漂点，用「局部气泡」调两个泡沫中心。
- 看向太阳倒影调「分布范围」，再调「光斑大小」与「边缘硬度」。提高亮光强度可能使非 HDR 画面高光截白。
- 看台阶的阴影。增大「阴影透底」让底部更清晰，调低「阴影反射比例」减少天空泛白。用「阴影水色」和「暗面岩石色」分开控制水和岩石，属于风格化近似，不模拟偏振。
- 阴影色分区依赖静态光照遮罩。改变太阳方向后需重新烘焙。动态物体可以触发白边，但不会自动更新这张图。

## 池底焦散

- 水面材质 Lagoon 的 Projected caustics 槽使用 Caustic 1。复制过的旧水面材质若缺图需手动补上。开启焦散时水池为同场景游戏相机请求深度纹理，折射可单独关闭。未写深度的透明物体不会独立接收焦散，遮挡仍参考烘焙光照图。

- 色散强度控制彩边与原始单色光纹的混合。色散宽度控制红、蓝相对绿色的偏移，单位为投影纹理周期的千分之一，随水深渐增。色散方向在世界 XZ 投影平面内旋转。
- 默认强度 0.74、宽度 9、方向 32°。把强度或宽度设为 0 可跳过额外四次贴图采样。只对水下光纹做 RGB 偏移，不影响物体轮廓。
- 阴影焦散强度默认 0.32，模拟暗部的间接光纹。调到 0 恢复直射遮蔽。只在受水面覆盖的区域有效，总光纹强度仍由「光纹强度」控制。

## 调节

- Extinction 是每米 RGB 消光。红色衰减越快，深水越青。Deep 调整散射近似色。直射光按到水面的光程衰减，水面以视线光程算合成透明度。
- Ripple 调双层法线，Foam 调接触窄带，Wet Band 为岩石湿带高度，Caustics 控制受光面的焦散。湿带随水位移动，不记录干燥时间。
- 播放时选中 Sun Court，点击 Tide Pool 组件顶部的 Test Ripple / 测试涟漪。Impact Point 设置世界 XZ 坐标。也可以调用 TidePool.Disturb(worldPosition, strength)。后一次替换前一次，无手部绑定、反射边界、流体求解或持续计算纹理。
- 白盒使用普通主相机。没有改项目渲染设置、构建场景列表或 XR Rig。水面只从上方观察。

## 接触泡沫、折射与反射

- Depth Contacts 默认开启。Game 相机按场景深度找不透明物体交界，场景视图使用编辑器提供的深度。没有写入深度的透明体不会产生可靠接触线。关闭后用烘焙地形高度近似岸线，移动方块不会被记录。
- Foam 控制白边与泡沫总量。Foam Inlet / Outlet 是世界 XZ 的两个局部中心，靠近接触面的白沫与程序化小泡更密。它们是水面图案，没有独立上浮粒子或流速求解。
- Refraction 默认 0.065。设为 0 关闭。折射采样越出画面或命中水面上方会退回原像素。波纹很强时可调到 0.03。仅在 Game 相机测试完整效果。
- Reflections 默认 Sky。Screen Space 在当前画面内短步进找不透明物体，画面边缘、遮挡区和细杆可能缺失，未命中回退天空。Planar 仅在播放时主相机单目使用，按半宽半高额外渲染一次并裁掉水下部分，立体相机回退天空。Reflection Mix 控制这两档相对天空的权重。
- 低成本组合为 Sky、Refraction 0、Depth Contacts 关闭。任一折射或屏幕反射需要颜色和深度复制，单开接触线只需深度。相机覆盖设置在渲染结束后恢复，无需修改 URP Asset。
- 静态日照采用预过滤的高度图 G 通道，在水下逐步加宽半影。R 通道始终按原分辨率读取。新放的方块能产生水线，但不会改动静态遮光数据。只有确定作为固定地形的物体才应参与重新烘焙。

## 深水渐隐与湿痕

- 「水体染色」默认从水下 0.52 米开始，经过 1.8 米过渡到深水底色。染色强度仅改变水色，保留原有光学吸收。
- 「水下物体渐隐」按水面到可见物体表面的垂直距离计算。默认从水下 1 米开始，到 6 米完全融入当地水色。结束深度应大于开始深度。渐隐强度设为 0 可单独关闭额外渐隐。反射、泡沫和太阳碎光保持独立。
- 开启动态接触时，深度来自相机，折射开启时优先使用保护后的水下采样。没有场景深度时回退到烘焙高度，未写深度的透明物体不能提供独立的渐隐深度。
- 「岩石湿痕」同时控制 Limestone 和接入 Tidal Wetness 的材质。湿带宽度控制水线以上范围，边缘起伏调不规则程度，斑块密度越高纹理越细。潮痕颜色控制上层，近水附着色和强度控制下层。斑块固定在世界空间，按当前水位移动，没有退潮后的干燥历史。
- 「接触泡沫与浮点 → 漂浮碎沫」在浅水复用 Uber 的 Foam 1，叠加不同速度的第二层漂移遮罩。设为 0 可隐藏碎沫，水线和小白点仍独立控制。
- TideStain.png 来自本地贴图目录的 solhsa.com - tutorials.png，作为线性灰度遮罩使用，来源授权未另行核实。

## 调整白盒

旧白盒默认保留原来的大水面与世界水位，烘焙范围默认 24 米。可直接在 Sun Court 根节点使用上述烘焙按钮，也可运行 Tools → Diatom → Tide Pool → Rebake height and sunlight。Create Sun Court 只在原始示例不存在时生成初始布局。

## 技术与素材

- Textures 中的 Normal 2.png、Caustic 1.png、Foam 1.png 来自 [MatrixRex / Uber-Stylized-Water](https://github.com/MatrixRex/Uber-Stylized-Water)，附原始 MIT 声明。参考双层法线、可调高光和接触泡沫溶解。
- 参考 [Ameye](https://ameye.dev/notes/realtime-caustics/) 的定向纹理叠加，在水面通过相机深度和逆视投影矩阵重建接收点。
- 参考 [HPWater](https://github.com/AshenOneArt/HPWater) 的消光和扰动概念，本项目独立实现近似，不含 HDRP 代码。岸区数据思路参考 [Ocean-URP](https://github.com/gasgiant/Ocean-URP)。
- 环境立方图由编辑器生成，兼作天空与默认反射。需要实时物体倒影时切换 Reflections。
