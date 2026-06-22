using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml.Linq;               // XElement 
using Microsoft.Win32;              // OpenFileDialog
using LiveCharts;                   // SeriesCollection, ChartValues<>
using LiveCharts.Wpf;               // LineSeries, ScatterSeries, DefaultGeometries
using LiveCharts.Defaults;          // ObservablePoint
using SamplingLayoutOptimizer.Models; // MeasurementPoint

namespace SamplingLayoutOptimizer.ViewModels
{
    // INotifyPropertyChanged を直接実装
    public class MainViewModel : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        private const double MinX = -12.75;
        private const double MaxX = 12.75;
        private const double MinY = -17.75;
        private const double MaxY = 17.75;
        private const double PlotSize = 420.0;

        // 内部保持
        private XElement _lastResultRoot;

        // 点情報
        public int TotalPointCount { get; set; }
        public int SelectedPointCount { get; set; }
        public int TargetPointCount { get; set; }

        // Measurement points collection (UI バインディング)
        public ObservableCollection<MeasurementPoint> MeasurementPoints { get; private set; }

        // 選択マーカー表示用テキスト
        private string _selectedMarkerText;
        public string SelectedMarkerText
        {
            get { return _selectedMarkerText; }
            set
            {
                if (_selectedMarkerText == value) return;
                _selectedMarkerText = value;
                OnPropertyChanged("SelectedMarkerText");
            }
        }

        // Chart Binding 用
        private SeriesCollection _measurementChartSeries;
        public SeriesCollection MeasurementChartSeries
        {
            get { return _measurementChartSeries; }
            set { if (_measurementChartSeries == value) return; _measurementChartSeries = value; OnPropertyChanged("MeasurementChartSeries"); }
        }

        private string[] _measurementChartLabels;
        public string[] MeasurementChartLabels
        {
            get { return _measurementChartLabels; }
            set { if (_measurementChartLabels == value) return; _measurementChartLabels = value; OnPropertyChanged("MeasurementChartLabels"); }
        }

        private Func<double, string> _measurementChartXFormatter;
        public Func<double, string> MeasurementChartXFormatter
        {
            get { return _measurementChartXFormatter; }
            set { if (_measurementChartXFormatter == value) return; _measurementChartXFormatter = value; OnPropertyChanged("MeasurementChartXFormatter"); }
        }

        private Func<double, string> _measurementChartYFormatter;
        public Func<double, string> MeasurementChartYFormatter
        {
            get { return _measurementChartYFormatter; }
            set { if (_measurementChartYFormatter == value) return; _measurementChartYFormatter = value; OnPropertyChanged("MeasurementChartYFormatter"); }
        }

        // 最後に計算した誤差（インデックスと対応）
        private double[] _lastErrors;
        // 選択中のチャートインデックス
        private int _selectedChartIndex = -1;

        //ヒートマップ画像Binding
        private BitmapSource _heatmapImage;
        public BitmapSource HeatmapImage
        {
            get => _heatmapImage;
            private set { if (_heatmapImage == value) return; _heatmapImage = value; OnPropertyChanged("HeatmapImage"); }
        }

        // カラーバー画像
        private BitmapSource _heatmapColorbar;
        public BitmapSource HeatmapColorbar
        {
            get => _heatmapColorbar;
            private set { if (_heatmapColorbar == value) return; _heatmapColorbar = value; OnPropertyChanged("HeatmapColorbar"); }
        }

        private double _shotWidth;
        public double ShotWidth
        {
            get { return _shotWidth; }
            set
            {
                if (_shotWidth == value) return;
                _shotWidth = value;
                OnPropertyChanged("ShotWidth");
                GenerateHeatmapBitmap(); // 値変更時に再生成
            }
        }

        private double _shotHeight;
        public double ShotHeight
        {
            get { return _shotHeight; }
            set
            {
                if (_shotHeight == value) return;
                _shotHeight = value;
                OnPropertyChanged("ShotHeight");
                GenerateHeatmapBitmap(); // 値変更時に再生成
            }
        }

        // モデル
        public ObservableCollection<CorrectionModelOption> CorrectionModels { get; private set; }

        private CorrectionModelOption _selectedCorrectionModel;
        public CorrectionModelOption SelectedCorrectionModel
        {
            get => _selectedCorrectionModel;
            set
            {
                if (_selectedCorrectionModel == value) return;
                _selectedCorrectionModel = value;
                OnPropertyChanged("SelectedCorrectionModel");
            }
        }

        // Expander状態
        public bool IsShotExpanded { get; set; }
        public bool IsModelExpanded { get; set; }
        public bool IsMeasurementPointsExpanded { get; set; }

        // コマンド
        public ICommand OpenFileCommand { get; private set; }
        public ICommand SaveFileCommand { get; private set; }
        public ICommand ExitCommand { get; private set; }
        public ICommand StartCalculationCommand { get; private set; }

        // コンストラクタ：コマンド初期化
        public MainViewModel()
        {
            MeasurementPoints = new ObservableCollection<MeasurementPoint>();
            MeasurementPoints.CollectionChanged += MeasurementPoints_CollectionChanged;

            OpenFileCommand = new RelayCommand(_ => OpenFile(), _ => true);
            SaveFileCommand = new RelayCommand(_ => SaveFile(), _ => false);
            ExitCommand = new RelayCommand(_ => Application.Current.Shutdown(), _ => true);
            StartCalculationCommand = new RelayCommand(_ => StartCalculation(), _ => MeasurementPoints.Any());

            // Chart 初期設定
            MeasurementChartSeries = new SeriesCollection();
            MeasurementChartLabels = new string[] { };
            MeasurementChartXFormatter = val => val.ToString("F0");
            MeasurementChartYFormatter = val => val.ToString("F4");

            CorrectionModels = new ObservableCollection<CorrectionModelOption>
            {
                new CorrectionModelOption { Key = "WxFy", DisplayName = "WxFy", Icon = LoadPackImage("pack://application:,,,/Resources/wxfy.png") },
                new CorrectionModelOption { Key = "W3F3", DisplayName = "W3F3", Icon = LoadPackImage("pack://application:,,,/Resources/w3f3.png") }
            };

            // 既定選択（任意）
            SelectedCorrectionModel = CorrectionModels.FirstOrDefault();
        }

        private void MeasurementPoints_CollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            TotalPointCount = MeasurementPoints.Count;
            SelectedPointCount = MeasurementPoints.Count(p => p.IsEvaluationPoint);

            // 表示用連番(ID列) を再割り当て
            for (int i = 0; i < MeasurementPoints.Count; i++)
            {
                MeasurementPoints[i].DisplayId = i + 1;
            }

            OnPropertyChanged("TotalPointCount");
            OnPropertyChanged("SelectedPointCount");
            OnPropertyChanged("MeasurementPoints");
            (StartCalculationCommand as RelayCommand)?.RaiseCanExecuteChanged();
        }

        private void OpenFile()
        {
            var dlg = new OpenFileDialog();
            dlg.Filter = "XML files (*.xml)|*.xml|All files (*.*)|*.*";
            bool? res = dlg.ShowDialog();
            if (res == true)
            {
                try
                {
                    var doc = XElement.Load(dlg.FileName);
                    _lastResultRoot = doc;
                    LoadMeasurementPointsFromXml(doc);
                    MessageBox.Show("Opened: " + dlg.FileName, "Open File", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Failed to open file: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void LoadMeasurementPointsFromXml(XElement root)
        {
            MeasurementPoints.Clear();

            // XML 内の ShotSize 要素を探して ShotWidth / ShotHeight に反映
            var shotElem = root.Descendants()
                .FirstOrDefault(e => e.Name.LocalName.IndexOf("ShotSize", StringComparison.OrdinalIgnoreCase) >= 0
                                  || e.Name.LocalName.IndexOf("Shot", StringComparison.OrdinalIgnoreCase) >= 0);
            if (shotElem != null)
            {
                var sx = TryGetDouble(shotElem, new[] { "X", "x", "Xmm", "Width" });
                var sy = TryGetDouble(shotElem, new[] { "Y", "y", "Ymm", "Height" });
                if (sx.HasValue) ShotWidth = sx.Value;
                if (sy.HasValue) ShotHeight = sy.Value;
            }

            var pointElements = root.Descendants()
                .Where(e => e.Name.LocalName.IndexOf("point", StringComparison.OrdinalIgnoreCase) >= 0)
                .ToList();

            if (!pointElements.Any())
            {
                pointElements = root.Elements().ToList();
            }

            int idx = 1;
            foreach (var e in pointElements)
            {
                int id = TryGetInt(e, new[] { "id", "Id", "PointId" }) ?? idx++;
                double? xmm = TryGetDouble(e, new[] { "x", "X", "Xmm", "X_mm" });
                double? ymm = TryGetDouble(e, new[] { "y", "Y", "Ymm", "Y_mm" });
                bool isFixed = TryGetBool(e, new[] { "fixed", "Fixed", "IsFixed" }) ?? false;
                bool isEval = TryGetBool(e, new[] { "eval", "Eval", "IsEvaluationPoint" }) ?? false;

                if (!xmm.HasValue || !ymm.HasValue) continue;

                double xPixel = 20 + ((xmm.Value - MinX) / (MaxX - MinX)) * PlotSize;
                double yPixel = 20 + ((MaxY - ymm.Value) / (MaxY - MinY)) * PlotSize;

                var mp = new MeasurementPoint();

                mp.PointId = id;
                mp.Xmm = xmm.Value;
                mp.Ymm = ymm.Value;
                mp.X = xPixel;
                mp.Y = yPixel;
                mp.IsFixed = isFixed;
                mp.IsEvaluationPoint = isEval;

                if (isEval)
                {
                    mp.Color = Brushes.Red;
                }
                else
                {
                    mp.Color = Brushes.DodgerBlue;
                }

                mp.MarkerStrokeBrush = Brushes.White;
                mp.MarkerStrokeThickness = 1.0;


                mp.PropertyChanged += (s, ev) =>
                {
                    if (ev.PropertyName == "IsEvaluationPoint")
                    {
                        SelectedPointCount = MeasurementPoints.Count(p => p.IsEvaluationPoint);
                        // 画面に更新を知らせる
                        OnPropertyChanged("SelectedPointCount");
                        // 色を 切り替える
                        //mp.Color = mp.IsEvaluationPoint ? Brushes.Red : Brushes.DodgerBlue;
                        // 3. 色を if 文で切り替える
                        if (mp.IsEvaluationPoint)
                        {
                            mp.Color = Brushes.Red;
                        }
                        else
                        {
                            mp.Color = Brushes.DodgerBlue;
                        }
                    }
                };

                MeasurementPoints.Add(mp);
            }

            // (DisplayId) 

            TotalPointCount = MeasurementPoints.Count;
            SelectedPointCount = MeasurementPoints.Count(p => p.IsEvaluationPoint);
            OnPropertyChanged("TotalPointCount");
            OnPropertyChanged("SelectedPointCount");
            OnPropertyChanged("MeasurementPoints");
            (StartCalculationCommand as RelayCommand)?.RaiseCanExecuteChanged();

            GenerateHeatmapBitmap(); // XML 読込後にヒートマップを生成
        }

        private int? TryGetInt(XElement e, string[] names)
        {
            foreach (var n in names)
            {
                var a = e.Attribute(n);
                if (a != null && int.TryParse(a.Value, out var v)) return v;
                var child = e.Element(n);
                if (child != null && int.TryParse(child.Value, out v)) return v;
            }
            return null;
        }

        private double? TryGetDouble(XElement e, string[] names)
        {
            foreach (var n in names)
            {
                var a = e.Attribute(n);
                if (a != null && double.TryParse(a.Value, NumberStyles.Any, CultureInfo.InvariantCulture, out var v)) return v;
                var child = e.Element(n);
                if (child != null && double.TryParse(child.Value, NumberStyles.Any, CultureInfo.InvariantCulture, out v)) return v;
            }
            return null;
        }

        private bool? TryGetBool(XElement e, string[] names)
        {
            foreach (var n in names)
            {
                var a = e.Attribute(n);
                if (a != null && bool.TryParse(a.Value, out var b)) return b;
                var child = e.Element(n);
                if (child != null && bool.TryParse(child.Value, out b)) return b;
            }
            return null;
        }

        private void SaveFile()
        {
            MessageBox.Show("Save not implemented yet.", "Save File", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void StartCalculation()
        {
            if (!MeasurementPoints.Any()) return;

            var evalPoints = MeasurementPoints.Where(p => p.IsEvaluationPoint).ToList();
            double cx = 0, cy = 0;
            if (evalPoints.Any())
            {
                cx = evalPoints.Average(p => p.Xmm);
                cy = evalPoints.Average(p => p.Ymm);
            }

            _lastErrors = MeasurementPoints.Select(p =>
            {
                double dx = p.Xmm - cx;
                double dy = p.Ymm - cy;
                return Math.Sqrt(dx * dx + dy * dy) * 0.001;
            }).ToArray();

            // 色定義（例: 青系）
            var blueColor = (Color)ColorConverter.ConvertFromString("#1f77b4");
            var blueBrush = new SolidColorBrush(blueColor);
            blueBrush.Freeze();

            MeasurementChartSeries.Clear();

            // LineSeries (折れ線)
            var lineValues = new ChartValues<ObservablePoint>();
            for (int i = 0; i < _lastErrors.Length; i++)
            {
                lineValues.Add(new ObservablePoint(i, _lastErrors[i]));
            }

            var line = new LineSeries
            {
                Title = "Estimated Error",
                Values = lineValues,
                PointGeometry = DefaultGeometries.Circle,
                StrokeThickness = 2,
                Fill = Brushes.Transparent,
                Stroke = blueBrush,
                PointGeometrySize = 6,    // 小さめの点
                LineSmoothness = 0,       // 直線でつなぐ
                ScalesYAt = 0
            };
            MeasurementChartSeries.Add(line);

            // 小さい丸
            var markerValues = new ChartValues<ObservablePoint>();
            for (int i = 0; i < _lastErrors.Length; i++)
            {
                markerValues.Add(new ObservablePoint(i, _lastErrors[i]));
            }
            var markers = new ScatterSeries
            {
                Title = "PointMarkers",
                Values = markerValues,
                Fill = blueBrush,
                Stroke = Brushes.White,
                PointGeometry = DefaultGeometries.Circle,
                MaxPointShapeDiameter = 6,
                MinPointShapeDiameter = 6,
                ScalesYAt = 0
            };
            MeasurementChartSeries.Add(markers);

            // 最初の点を大きく表示（トップの大きな点）
            if (_lastErrors.Length > 0)
            {
                var firstVals = new ChartValues<ObservablePoint> { new ObservablePoint(0, _lastErrors[0]) };
                var firstPoint = new ScatterSeries
                {
                    Title = "FirstPoint",
                    Values = firstVals,
                    Fill = blueBrush,
                    Stroke = Brushes.White,
                    PointGeometry = DefaultGeometries.Circle,
                    MaxPointShapeDiameter = 12,
                    MinPointShapeDiameter = 12,
                    ScalesYAt = 0
                };
                MeasurementChartSeries.Add(firstPoint);
            }

            //　赤い★
            UpdateSelectedMarkerSeries();

            MeasurementChartLabels = MeasurementPoints.Select(p => p.PointId.ToString()).ToArray();
            MeasurementChartXFormatter = val =>
            {
                int idx = (int)Math.Round(val);
                if (idx >= 0 && idx < MeasurementChartLabels.Length) return MeasurementChartLabels[idx];
                return val.ToString("F0");
            };
            MeasurementChartYFormatter = val => val.ToString("F4");

            OnPropertyChanged("MeasurementChartSeries");
            OnPropertyChanged("MeasurementChartLabels");
            OnPropertyChanged("MeasurementChartXFormatter");
            OnPropertyChanged("MeasurementChartYFormatter");

            GenerateHeatmapBitmap(); // 計算後にヒートマップを生成
        }

        // 選択マーカーシリーズを更新する（赤い★）
        private void UpdateSelectedMarkerSeries()
        {

            var existing = MeasurementChartSeries.FirstOrDefault(s => s.Title == "SelectedMarker");
            if (existing != null) MeasurementChartSeries.Remove(existing);

            if (_lastErrors == null) return;
            if (_selectedChartIndex < 0 || _selectedChartIndex >= _lastErrors.Length) return;

            // 星形パス（シンプルな5角星）
            var starPath = Geometry.Parse("M 0,-6 L 1.8,-1.8 L 6,-1.8 L 2.6,1 L 3.8,6 L 0,3 L -3.8,6 L -2.6,1 L -6,-1.8 L -1.8,-1.8 Z");
            var vals = new ChartValues<ObservablePoint> { new ObservablePoint(_selectedChartIndex, _lastErrors[_selectedChartIndex]) };

            var sel = new ScatterSeries
            {
                Title = "SelectedMarker",
                Values = vals,
                Fill = Brushes.Red,
                Stroke = Brushes.DarkRed,
                PointGeometry = starPath,
                MaxPointShapeDiameter = 18, 
                MinPointShapeDiameter = 18, 
                ScalesYAt = 0
            };

            MeasurementChartSeries.Add(sel);
        }

        public void MarkChartPoint(int index, double y)
        {
            if (index < 0 || index >= MeasurementPoints.Count) return;
            var p = MeasurementPoints[index];
            // 選択状態を切り替える（必要なら単一選択にする）
            // ここではクリックでその点を評価点にする
            p.IsEvaluationPoint = true;
            SelectedMarkerText = $"ID:{p.PointId} X:{p.Xmm:F3} Y:{p.Ymm:F3}";

            // 赤い★位置　移動
            _selectedChartIndex = index;
            UpdateSelectedMarkerSeries();
            OnPropertyChanged("SelectedMarkerText");
        }

 
        private void GenerateHeatmapBitmap()
        {
            if (MeasurementPoints == null || !MeasurementPoints.Any())
            {
                HeatmapImage = null;
                HeatmapColorbar = null;
                return;
            }

            double sw = ShotWidth; if (sw <= 0) sw = MaxX - MinX;
            double sh = ShotHeight; if (sh <= 0) sh = MaxY - MinY;

            // 出力ピクセル（ショット比率を反映）
            int baseSize = 420;
            int w = Math.Max(160, (int)Math.Round(baseSize * (sw / (MaxX - MinX))));
            int h = Math.Max(160, (int)Math.Round(baseSize * (sh / (MaxY - MinY))));
            w = Math.Min(800, w); h = Math.Min(800, h);

            // グリッド
            double[,] grid = new double[h, w];
            double halfW = sw / 2.0;
            double halfH = sh / 2.0;
            double sigma = Math.Max(2.0, Math.Min(w, h) * 0.03);
            double twoSigma2 = 2 * sigma * sigma;

            foreach (var p in MeasurementPoints)
            {
                double nx = (p.Xmm + halfW) / sw;
                double ny = (halfH - p.Ymm) / sh; // 上左原点
                if (double.IsNaN(nx) || double.IsNaN(ny)) continue;
                int cx = (int)Math.Round(nx * (w - 1));
                int cy = (int)Math.Round(ny * (h - 1));
                int radius = (int)Math.Ceiling(sigma * 3);
                int x0 = Math.Max(0, cx - radius);
                int x1 = Math.Min(w - 1, cx + radius);
                int y0 = Math.Max(0, cy - radius);
                int y1 = Math.Min(h - 1, cy + radius);

                for (int yy = y0; yy <= y1; yy++)
                {
                    double dy = yy - cy; double dy2 = dy * dy;
                    for (int xx = x0; xx <= x1; xx++)
                    {
                        double dx = xx - cx;
                        grid[yy, xx] += Math.Exp(-(dx * dx + dy2) / twoSigma2);
                    }
                }
            }

            // 正規化
            double max = 0;
            for (int yy = 0; yy < h; yy++)
                for (int xx = 0; xx < w; xx++)
                    if (grid[yy, xx] > max) max = grid[yy, xx];
            if (max <= 0) max = 1.0;

            // ピクセル作成（BGRA: alpha を 255 にしてプレマルチ問題を避ける）
            int stride = w * 4;
            byte[] pixels = new byte[h * stride];
            for (int yy = 0; yy < h; yy++)
            {
                for (int xx = 0; xx < w; xx++)
                {
                    double v = Math.Min(1.0, grid[yy, xx] / max);
                    Color c = MapToColor(v); // 0..1 -> 色
                    int idx = yy * stride + xx * 4;
                    pixels[idx + 0] = c.B;
                    pixels[idx + 1] = c.G;
                    pixels[idx + 2] = c.R;
                    pixels[idx + 3] = 255; // 完全不透明にする（レンダリングで色が変わるのを防ぐ）
                }
            }

            // 基本ヒートマップ画像を作成（Bgra32, alpha=255 なので描画時に色のズレが減る）
            var heat = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, pixels, stride);

            // 描画用ビジュアルにメッシュ、軸線、点、角マーカーを重ねる
            // NOTE: HeatmapImage はヒート本体サイズ (w x h) のみを使い、
            // カラーバーは別画像(HeatmapColorbar)として扱うことで "余白の白帯" を排除する
            int canvasW = w;
            int canvasH = h;
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                // 背景（ヒート画像領域のみ）
                dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, canvasW, canvasH));

                // ヒート画像をキャンバスの左上(0,0)〜(w,h) にそのまま描画（拡大・縮小を避ける）
                dc.DrawImage(heat, new Rect(0, 0, w, h));

                // 三角メッシュ（規則格子を対角線で分割）を薄く描画
                var meshPen = new Pen(new SolidColorBrush(Color.FromArgb(28, 100, 100, 100)), 1);
                meshPen.Freeze();
                int cell = Math.Max(12, Math.Min(w, h) / 20);
                for (int yy = 0; yy <= h; yy += cell)
                {
                    for (int xx = 0; xx <= w; xx += cell)
                    {
                        // 右下対角線
                        if (xx + cell <= w && yy + cell <= h)
                            dc.DrawLine(meshPen, new Point(xx, yy), new Point(xx + cell, yy + cell));
                        // 左下対角線
                        if (xx + cell <= w && yy - cell >= 0)
                            dc.DrawLine(meshPen, new Point(xx, yy), new Point(xx + cell, yy - cell));
                    }
                }

                // 中心軸（淡いグレー）
                var axisPen = new Pen(new SolidColorBrush(Color.FromArgb(120, 120, 120, 120)), 1.2);
                axisPen.Freeze();
                dc.DrawLine(axisPen, new Point(w / 2.0, 0), new Point(w / 2.0, h));
                dc.DrawLine(axisPen, new Point(0, h / 2.0), new Point(w, h / 2.0));

                // MeasurementPoints を黒丸で表示（白縁）
                foreach (var p in MeasurementPoints)
                {
                    double nx = (p.Xmm + halfW) / sw;
                    double ny = (halfH - p.Ymm) / sh;
                    if (double.IsNaN(nx) || double.IsNaN(ny)) continue;
                    double px = nx * (w - 1);
                    double py = ny * (h - 1);

                    // 白縁
                    dc.DrawEllipse(Brushes.White, null, new Point(px, py), 5.0, 5.0);
                    // 黒点
                    dc.DrawEllipse(Brushes.Black, null, new Point(px, py), 3.0, 3.0);
                }

                // Shot の角（赤四角）を描画
                var cornerBrush = Brushes.Red;
                double[] cx = { -halfW, halfW };
                double[] cy = { halfH, -halfH };
                foreach (var x in cx)
                    foreach (var y in cy)
                    {
                        double nx = (x + halfW) / sw;
                        double ny = (halfH - y) / sh;
                        double px = nx * (w - 1);
                        double py = ny * (h - 1);
                        dc.DrawRectangle(cornerBrush, null, new Rect(px - 4, py - 4, 8, 8));
                    }

                // 枠線（ヒート画像領域に合わせ、ピクセル整列のため半ピクセルオフセット）
                var borderPen = new Pen(new SolidColorBrush(Color.FromArgb(200, 150, 150, 150)), 1.0);
                borderPen.Freeze();
                dc.DrawRectangle(null, borderPen, new Rect(0.5, 0.5, w - 1, h - 1));
            }

            var rtb = new RenderTargetBitmap(canvasW, canvasH, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            HeatmapImage = rtb;

            // カラーバー作成（縦長） — HeatmapImage と別で表示する
            int cbW = 24;
            int cbH = h;
            var dv2 = new DrawingVisual();
            using (var dc = dv2.RenderOpen())
            {
                var lg = new LinearGradientBrush();
                lg.StartPoint = new Point(0, 1);
                lg.EndPoint = new Point(0, 0);
                lg.GradientStops.Add(new GradientStop(Color.FromRgb(140, 180, 255), 0.0));
                lg.GradientStops.Add(new GradientStop(Color.FromRgb(80, 200, 200), 0.25));
                lg.GradientStops.Add(new GradientStop(Color.FromRgb(120, 220, 140), 0.5));
                lg.GradientStops.Add(new GradientStop(Color.FromRgb(240, 200, 80), 0.75));
                lg.GradientStops.Add(new GradientStop(Color.FromRgb(200, 60, 60), 1.0));
                dc.DrawRectangle(lg, null, new Rect(0, 0, cbW, cbH));

                var pen = new Pen(Brushes.Gray, 1);
                pen.Freeze();
                dc.DrawRectangle(null, pen, new Rect(0.5, 0.5, cbW - 1, cbH - 1));
            }
            var cbRtb = new RenderTargetBitmap(cbW, cbH, 96, 96, PixelFormats.Pbgra32);
            cbRtb.Render(dv2);
            HeatmapColorbar = cbRtb;
        }

        // 追加: カラーマップ補助関数（GenerateHeatmapBitmap の下かクラス内に追加）
        private Color LerpColor(Color a, Color b, double t)
        {
            byte r = (byte)(a.R + (b.R - a.R) * t);
            byte g = (byte)(a.G + (b.G - a.G) * t);
            byte bl = (byte)(a.B + (b.B - a.B) * t);
            return Color.FromRgb(r, g, bl);
        }

        private Color MapToColor(double v)
        {
            // v は 0..1 を想定。RdYlBu-ish のストップを使用して補間する
            var stops = new[]
            {
                new KeyValuePair<double, Color>(0.0, (Color)ColorConverter.ConvertFromString("#2B83BA")), // deep blue
                new KeyValuePair<double, Color>(0.25, (Color)ColorConverter.ConvertFromString("#ABD9E9")), 
                new KeyValuePair<double, Color>(0.5, (Color)ColorConverter.ConvertFromString("#FFFFBF")), // center
                new KeyValuePair<double, Color>(0.75, (Color)ColorConverter.ConvertFromString("#FCAE61")),
                new KeyValuePair<double, Color>(1.0, (Color)ColorConverter.ConvertFromString("#D7191C"))  // red
            };

            if (double.IsNaN(v)) v = 0.0;
            v = Math.Max(0.0, Math.Min(1.0, v));

            for (int i = 0; i < stops.Length - 1; i++)
            {
                var a = stops[i];
                var b = stops[i + 1];
                if (v >= a.Key && v <= b.Key)
                {
                    double t = (v - a.Key) / (b.Key - a.Key);
                    return LerpColor(a.Value, b.Value, t);
                }
            }
            return stops.Last().Value;
        }

        // ヘルパー: pack URI から ImageSource を読み込む（MainViewModel 内に追加）
        private ImageSource LoadPackImage(string packUri)
        {
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.UriSource = new Uri(packUri, UriKind.Absolute);
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.EndInit();
                bmp.Freeze();
                return bmp;
            }
            catch
            {
                return null;
            }
        }
    }

    // 新規: 補正モデル用の小さな DTO（ファイル内の適切な位置に追加）
    public class CorrectionModelOption
    {
        public string Key { get; set; }           // 内部識別子
        public string DisplayName { get; set; }   // 表示テキスト
        public ImageSource Icon { get; set; }     // サムネイル画像
    }
}