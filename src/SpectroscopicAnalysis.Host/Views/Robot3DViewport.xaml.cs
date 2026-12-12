using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Threading;
using HelixToolkit.Wpf;
using SpectroscopicAnalysis.Host.RobotMonitor;
using SpectroscopicAnalysis.Host.ViewModels;

namespace SpectroscopicAnalysis.Host.Views;

/// <summary>
/// 机器人三维视口（纯视觉控件，开发规范 3.3：code-behind 仅纯视觉行为）。
/// 启动时异步加载 Assets/Robot 的 rig.json + STL 分件（tools/robot-assets 管线产物），
/// 按关节链构建嵌套 ModelVisual3D（FK 由 WPF 变换层级自然组合）；订阅 VM 关节角逐帧应用旋转。
/// </summary>
public partial class Robot3DViewport
{
    /// <summary>关节链节点（嵌套视觉树；变换实例缓存逐帧只改角度，避免分配）。</summary>
    private sealed class JointNode
    {
        public required string Id { get; init; }
        public required ModelVisual3D Visual { get; init; }
        public required AxisAngleRotation3D Rotation { get; init; }
        public JointNode? Child { get; set; }
    }

    /// <summary>工位标记（名称 → 需换色的几何件；高亮时统一换刷）。</summary>
    private readonly Dictionary<string, List<GeometryModel3D>> _stationMarkers = new();

    /// <summary>工位标记高亮/空闲刷（主题资源，加载时取一次）。</summary>
    private Brush? _markerIdleBrush;
    private Brush? _markerActiveBrush;

    private JointNode? _chainHead;

    public Robot3DViewport()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        // 相机（Z 轴向上；机器人前方 +X，从右前上方观察整机，可鼠标左键旋转/滚轮缩放）
        Viewport.Camera = new PerspectiveCamera
        {
            Position = new Point3D(2100, -1800, 1350),
            LookDirection = new Vector3D(-2050, 1800, -850),
            UpDirection = new Vector3D(0, 0, 1),
            FieldOfView = 42,
            NearPlaneDistance = 10,
            FarPlaneDistance = 30000,
        };
        GroundGrid.Fill = (TryFindResource("Brush.Border.Default") as Brush) ?? Brushes.LightGray;
        _markerIdleBrush = (TryFindResource("Brush.Text.Disabled") as Brush) ?? Brushes.LightGray;
        _markerActiveBrush = (TryFindResource("Brush.Robot.Wrist") as Brush) ?? Brushes.DodgerBlue;

        if (DataContext is not RobotAnimationViewModel vm)
        {
            return;
        }

        // Loaded 在控件每次重新挂回视觉树时触发（页面/标签切换往返）：场景只构建一次，
        // 重复触发直接按当前关节角刷新，避免机器人/标记被重复叠加出现“两个机器人”
        if (_sceneReady)
        {
            ApplyJointAngles(vm.JointAngles);
            return;
        }

        _sceneReady = true; // 提前置位防并发重入（加载期间 Loaded 再次触发不会二次构建）
        vm.PropertyChanged += OnViewModelPropertyChanged;
        BuildStationMarkers();
        BuildRacks();
        if (!await LoadRobotAsync())
        {
            _sceneReady = false; // 加载失败允许下次挂载时重试
            return;
        }

        // 加载完成立即应用当前关节角（VM 可能在加载期间已推进动画）
        ApplyJointAngles(vm.JointAngles);
    }

    /// <summary>场景（相机/标记/机器人模型）是否已构建完成（幂等加载守卫）。</summary>
    private bool _sceneReady;

    /// <summary>异步加载 rig.json 与各分件 STL（I/O 与网格解析在后台线程；组合在 UI 线程）。返回是否加载成功。</summary>
    private async Task<bool> LoadRobotAsync()
    {
        try
        {
            var assetsDir = Path.Combine(AppContext.BaseDirectory, "Assets", "Robot");
            var (joints, partFiles) = await Task.Run(() => LoadRig(assetsDir));
            // STL 解析在后台线程（几何逐件冻结解除线程亲和）；材质为 UI 资源，须在 UI 线程组装
            var loadedGeometries = await Task.Run(() => LoadPartGeometries(assetsDir, partFiles));
            var loadedModels = BuildPartModels(loadedGeometries);

            // ===== 构建嵌套关节链：J1 → J2 → … → J6（FK 由视觉树层级自然组合） =====
            JointNode? head = null;
            JointNode? tail = null;
            foreach (var j in joints)
            {
                var rotation = new AxisAngleRotation3D(j.Axis, 0);
                var node = new JointNode
                {
                    Id = j.Id,
                    Visual = new ModelVisual3D
                    {
                        Transform = new RotateTransform3D(rotation, j.Pivot),
                    },
                    Rotation = rotation,
                };
                if (tail is null)
                {
                    head = node;
                }
                else
                {
                    tail.Visual.Children.Add(node.Visual);
                    tail.Child = node;   // 维护链引用：分件挂载与关节角应用都沿 Child 查找
                }

                tail = node;
            }

            _chainHead = head;

            // 分件按所属关节挂进对应节点（joint=null → 静态根，不参与任何关节旋转）
            var robotRoot = new ModelVisual3D();
            var staticGroup = new Model3DGroup();
            foreach (var (model, joint) in loadedModels)
            {
                var node = FindNode(head, joint);
                if (node is null)
                {
                    staticGroup.Children.Add(model);
                }
                else
                {
                    if (node.Visual.Content is not Model3DGroup group)
                    {
                        group = new Model3DGroup();
                        node.Visual.Content = group;
                    }

                    group.Children.Add(model);
                }
            }

            if (head is not null)
            {
                // 根 = 静态件 + J1 关节子树
                robotRoot.Children.Add(new ModelVisual3D { Content = staticGroup });
                robotRoot.Children.Add(head.Visual);
            }
            else
            {
                robotRoot.Content = staticGroup;
            }

            // 不清空 RobotRoot：工位标记已在加载前构建（BuildStationMarkers），场景由 _sceneReady 保证只构建一次
            RobotRoot.Children.Add(robotRoot);
            LoadingHint.Visibility = Visibility.Collapsed;
            return true;
        }
        catch (Exception)
        {
            // 资产缺失/损坏不阻断主控台：保留加载提示为错误文案（模型动画降级为不可用）
            LoadingHint.Text = "机器人模型加载失败（资产缺失）";
            return false;
        }
    }

    /// <summary>沿关节链查找节点（joint=null 返回 null 表示静态）。</summary>
    private static JointNode? FindNode(JointNode? head, string? joint)
    {
        if (joint is null)
        {
            return null;
        }

        for (var node = head; node is not null; node = node.Child)
        {
            if (node.Id == joint)
            {
                return node;
            }
        }

        return null;
    }

    /// <summary>VM 关节角/工位变化 → 应用到关节链与标记高亮（每帧 6 次角度赋值，代价可忽略）。</summary>
    private void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (sender is not RobotAnimationViewModel vm)
        {
            return;
        }

        if (e.PropertyName == nameof(RobotAnimationViewModel.JointAngles))
        {
            ApplyJointAngles(vm.JointAngles);
        }
        else if (e.PropertyName == nameof(RobotAnimationViewModel.ActiveStationName))
        {
            UpdateStationHighlight(vm.ActiveStationName);
        }
    }

    /// <summary>构建虚拟工位标记：立柱（地面→标记点）+ 悬停托板 + 3D 文字标签（原点无标记）。</summary>
    private void BuildStationMarkers()
    {
        var markersRoot = new ModelVisual3D();
        var labelBrush = (TryFindResource("Brush.Text.Secondary") as Brush) ?? Brushes.Gray;
        foreach (var station in RobotStations.Points)
        {
            var isHome = station.MarkerX == 0 && station.MarkerY == 0 && station.MarkerZ == 0;
            if (isHome || _markerIdleBrush is null || _markerActiveBrush is null)
            {
                continue;
            }

            var group = new Model3DGroup();
            var geometries = new List<GeometryModel3D>();

            // 立柱：地面到标记点下沿的细方柱
            var pole = CreateBoxModel(
                new Point3D(station.MarkerX, station.MarkerY, (station.MarkerZ - 5) / 2),
                8, 8, station.MarkerZ - 5, _markerIdleBrush);
            geometries.Add(pole);
            group.Children.Add(pole);

            // 悬停托板：标记点处的薄板（法兰对位目标）
            var pad = CreateBoxModel(
                new Point3D(station.MarkerX, station.MarkerY, station.MarkerZ - 5),
                90, 90, 10, _markerIdleBrush);
            geometries.Add(pad);
            group.Children.Add(pad);

            // 文字标签：托板上方
            var label = new TextVisual3D
            {
                Text = station.Name,
                Foreground = labelBrush,
                Height = 48,
                Position = new Point3D(station.MarkerX, station.MarkerY, station.MarkerZ + 55),
                TextDirection = new Vector3D(1, 0, 0),
                UpDirection = new Vector3D(0, 0, 1),
            };

            _stationMarkers[station.Name] = geometries;
            // 几何件入 Model3DGroup，3D 文字标签是 Visual3D——统一挂到 ModelVisual3D 下
            var stationVisual = new ModelVisual3D { Content = group };
            stationVisual.Children.Add(label);
            markersRoot.Children.Add(stationVisual);
        }

        RobotRoot.Children.Add(markersRoot);
    }

    /// <summary>
    /// 构建货架三维示意（参考设备实照：每货架 5 列 × 5 层 U 形样品托架 + 立柱 + 基座横梁）。
    /// 两个货架对应软件货架 1（A01–E05）/ 货架 2（P01–P25），布置在工位标记后方 +X 侧、托架朝向机器人。
    /// 配色用中性灰（与工位高亮蓝色区分语义）；本期为静态示意，占用状态高亮留待后续接入 RackDirectory。
    /// </summary>
    private void BuildRacks()
    {
        if (_markerIdleBrush is null)
        {
            return;
        }

        var labelBrush = (TryFindResource("Brush.Text.Secondary") as Brush) ?? Brushes.Gray;
        var bracketBrush = (TryFindResource("Brush.Border.Strong") as Brush)
            ?? (TryFindResource("Brush.Text.Secondary") as Brush) ?? Brushes.SlateGray;
        var racksRoot = new ModelVisual3D();

        // 货架几何参数（装配位姿世界系 mm）：5 列沿 Y 间距 120，5 层沿 Z 间距 115
        const double columnCount = 5;
        const double levelCount = 5;
        const double columnPitch = 120.0;
        const double levelPitch = 115.0;
        const double rackHeight = 760.0;      // 立柱高度
        const double baseZ = 20.0;            // 基座横梁中心高度
        (double X, double YCenter, string Label)[] racks =
        [
            (980.0, 860.0, "货架1"),   // A01–E05
            (980.0, -860.0, "货架2"),  // P01–P25
        ];

        foreach (var (rackX, yCenter, label) in racks)
        {
            var group = new ModelVisual3D();

            // 基座横梁：沿 Y 贯通 5 列
            group.Children.Add(new ModelVisual3D
            {
                Content = CreateBoxModel(
                    new Point3D(rackX, yCenter, baseZ), 60, columnPitch * columnCount + 40, 40, _markerIdleBrush),
            });

            // 5 列立柱 + 每列 5 层 U 形托架（底板 + 背板，托臂朝 -X 伸向机器人）
            for (var c = 0; c < columnCount; c++)
            {
                var y = yCenter + (c - (columnCount - 1) / 2) * columnPitch;
                group.Children.Add(new ModelVisual3D
                {
                    Content = CreateBoxModel(
                        new Point3D(rackX, y, rackHeight / 2 + baseZ), 40, 40, rackHeight, _markerIdleBrush),
                });

                for (var l = 0; l < levelCount; l++)
                {
                    var z = 150.0 + l * levelPitch;
                    // 托架底板（样品放置面）
                    group.Children.Add(new ModelVisual3D
                    {
                        Content = CreateBoxModel(new Point3D(rackX - 45, y, z), 90, 90, 8, bracketBrush),
                    });
                    // 托架背板（U 形槽立沿，靠立柱侧）
                    group.Children.Add(new ModelVisual3D
                    {
                        Content = CreateBoxModel(new Point3D(rackX - 85, y, z + 25), 10, 90, 50, bracketBrush),
                    });
                }
            }

            // 货架标签（顶部）
            group.Children.Add(new TextVisual3D
            {
                Text = label,
                Foreground = labelBrush,
                Height = 44,
                Position = new Point3D(rackX, yCenter, rackHeight + baseZ + 50),
                TextDirection = new Vector3D(1, 0, 0),
                UpDirection = new Vector3D(0, 0, 1),
            });

            racksRoot.Children.Add(group);
        }

        RobotRoot.Children.Add(racksRoot);
    }

    /// <summary>生成中心对齐的轴对齐长方体网格模型（网格冻结；材质共享刷便于高亮换色）。</summary>
    private static GeometryModel3D CreateBoxModel(Point3D center, double sizeX, double sizeY, double sizeZ, Brush brush)
    {
        var hx = sizeX / 2;
        var hy = sizeY / 2;
        var hz = sizeZ / 2;
        var x0 = center.X - hx;
        var x1 = center.X + hx;
        var y0 = center.Y - hy;
        var y1 = center.Y + hy;
        var z0 = center.Z - hz;
        var z1 = center.Z + hz;

        var mesh = new MeshGeometry3D();
        Point3D p(double x, double y, double z) => new(x, y, z);
        void AddQuad(Point3D a, Point3D b, Point3D c, Point3D d)
        {
            mesh.Positions.Add(a);
            mesh.Positions.Add(b);
            mesh.Positions.Add(c);
            mesh.Positions.Add(d);
            var baseIndex = mesh.Positions.Count - 4;
            mesh.TriangleIndices.Add(baseIndex);
            mesh.TriangleIndices.Add(baseIndex + 1);
            mesh.TriangleIndices.Add(baseIndex + 2);
            mesh.TriangleIndices.Add(baseIndex);
            mesh.TriangleIndices.Add(baseIndex + 2);
            mesh.TriangleIndices.Add(baseIndex + 3);
        }

        // 六个面（外向绕序）
        AddQuad(p(x0, y0, z1), p(x1, y0, z1), p(x1, y1, z1), p(x0, y1, z1));   // 顶
        AddQuad(p(x0, y1, z0), p(x1, y1, z0), p(x1, y0, z0), p(x0, y0, z0));   // 底
        AddQuad(p(x0, y0, z0), p(x1, y0, z0), p(x1, y0, z1), p(x0, y0, z1));   // -Y
        AddQuad(p(x1, y1, z0), p(x0, y1, z0), p(x0, y1, z1), p(x1, y1, z1));   // +Y
        AddQuad(p(x1, y0, z0), p(x1, y1, z0), p(x1, y1, z1), p(x1, y0, z1));   // +X
        AddQuad(p(x0, y1, z0), p(x0, y0, z0), p(x0, y0, z1), p(x0, y1, z1));   // -X

        var model = new GeometryModel3D
        {
            Geometry = mesh,
            Material = new DiffuseMaterial { Brush = brush },
            BackMaterial = new DiffuseMaterial { Brush = brush },
        };
        // 只冻结几何（解除线程亲和），材质保持可写以支持高亮换色
        if (mesh.CanFreeze)
        {
            mesh.Freeze();
        }

        return model;
    }

    /// <summary>按当前工位切换标记高亮（作业工位主色，其余空闲灰）。</summary>
    private void UpdateStationHighlight(string? activeStation)
    {
        foreach (var (name, geometries) in _stationMarkers)
        {
            var brush = name == activeStation ? _markerActiveBrush : _markerIdleBrush;
            if (brush is null)
            {
                continue;
            }

            foreach (var geometry in geometries)
            {
                if (geometry.Material is DiffuseMaterial material)
                {
                    material.Brush = brush;
                }
            }
        }
    }

    private void ApplyJointAngles(double[] angles)
    {
        var i = 0;
        for (var node = _chainHead; node is not null && i < angles.Length; node = node.Child, i++)
        {
            node.Rotation.Angle = angles[i];
        }
    }

    // ==================== rig.json 解析与 STL 加载（后台线程） ====================

    private sealed record RigJoint(string Id, Vector3D Axis, Point3D Pivot);

    private static (List<RigJoint> Joints, List<(string File, string? Joint)> Parts) LoadRig(string assetsDir)
    {
        using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(assetsDir, "rig.json")));
        var joints = new List<RigJoint>();
        foreach (var j in doc.RootElement.GetProperty("joints").EnumerateArray())
        {
            joints.Add(new RigJoint(
                j.GetProperty("id").GetString() ?? string.Empty,
                ToVector(j.GetProperty("axis")),
                ToPoint(j.GetProperty("pivot"))));
        }

        var parts = new List<(string, string?)>();
        foreach (var p in doc.RootElement.GetProperty("parts").EnumerateArray())
        {
            parts.Add((p.GetProperty("file").GetString() ?? string.Empty,
                p.TryGetProperty("joint", out var joint) && joint.ValueKind == System.Text.Json.JsonValueKind.String
                    ? joint.GetString()
                    : null));
        }

        return (joints, parts);
    }

    private static Vector3D ToVector(System.Text.Json.JsonElement el) => new(
        el[0].GetDouble(), el[1].GetDouble(), el[2].GetDouble());

    private static Point3D ToPoint(System.Text.Json.JsonElement el) => new(
        el[0].GetDouble(), el[1].GetDouble(), el[2].GetDouble());

    /// <summary>后台线程逐件读取 STL（MeshGeometry3D 冻结解除线程亲和；失败分件跳过不阻断）。</summary>
    private static List<(MeshGeometry3D Mesh, string File, string? Joint)> LoadPartGeometries(
        string assetsDir, List<(string File, string? Joint)> parts)
    {
        var result = new List<(MeshGeometry3D, string, string?)>();
        foreach (var (file, joint) in parts)
        {
            var path = Path.Combine(assetsDir, file);
            if (!File.Exists(path))
            {
                continue;
            }

            var reader = new StLReader();
            var group = reader.Read(path);
            if (group is null)
            {
                continue;
            }

            foreach (var child in group.Children)
            {
                if (child is GeometryModel3D { Geometry: MeshGeometry3D mesh } gm)
                {
                    if (gm.Material is null)
                    {
                        gm.Material = new DiffuseMaterial();
                    }

                    mesh.Freeze();
                    result.Add((mesh, file, joint));
                    break;
                }
            }
        }

        return result;
    }

    /// <summary>UI 线程组装分件模型（材质取主题资源刷；文件名约定：base*→基座灰 / wrist*→腕部主色 / 其余→机身浅灰）。</summary>
    private List<(Model3D Model, string? Joint)> BuildPartModels(
        List<(MeshGeometry3D Mesh, string File, string? Joint)> geometries)
    {
        var result = new List<(Model3D, string?)>();
        foreach (var (mesh, file, joint) in geometries)
        {
            var body = new MaterialGroup();
            body.Children.Add(new DiffuseMaterial { Brush = MaterialBrushFor(file) });
            body.Children.Add(new SpecularMaterial
            {
                Brush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0xEE, 0xEE, 0xEE)),
                SpecularPower = 40,
            });
            var model = new GeometryModel3D
            {
                Geometry = mesh,
                Material = body,
                BackMaterial = body,
            };
            result.Add((model, joint));
        }

        return result;
    }

    /// <summary>分件材质刷（只取主题资源键，禁止硬编码——开发规范 UI 规则 7；后台线程取自 App 级字典）。</summary>
    private static Brush MaterialBrushFor(string file)
    {
        var key = file.StartsWith("base", StringComparison.OrdinalIgnoreCase) ? "Brush.Robot.Base"
            : file.StartsWith("wrist", StringComparison.OrdinalIgnoreCase) ? "Brush.Robot.Wrist"
            : "Brush.Robot.Body";
        return System.Windows.Application.Current.TryFindResource(key) as Brush ?? Brushes.Gray;
    }
}
