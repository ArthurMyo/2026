using LiveCharts;
using SamplingLayoutOptimizer.ViewModels;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using SamplingLayoutOptimizer.Views; // ImageWindow が SamplingLayoutOptimizer.Views 名前空間に存在する場合


namespace SamplingLayoutOptimizer.Views
{
    public class ImageWindow : Window
    {
        public void SetCaption(string caption)
        {
            this.Title = caption;
        }

        public void SetImage(ImageSource image)
        {
            // 画像表示用のロジックをここに実装
        }
    }
}


namespace SamplingLayoutOptimizer.Views
{
    /// <summary>
    /// MainWindow.xaml の相互作用ロジック
    /// </summary>
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
            DataContext = new MainViewModel();
        }

        // LiveCharts の DataClick ハンドラ：クリックした点の情報を用いて画像プレビューを開く
        private void CartesianChart_DataClick(object sender, ChartPoint chartPoint)
        {
            var vm = DataContext as MainViewModel;
            if (vm == null || chartPoint == null) return;

            // chartPoint.Key をインデックスとして利用（Index プロパティは存在しないため）
            int clickedIndex = chartPoint.Key;
            double y = chartPoint.Y;

            // ViewModel にマーク追加を依頼（チャート上にマーカーが表示される）
            vm.MarkChartPoint(clickedIndex, y);
        }
    }
}