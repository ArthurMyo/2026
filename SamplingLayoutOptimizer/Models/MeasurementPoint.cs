using System.ComponentModel;
using System.Windows.Media;

namespace SamplingLayoutOptimizer.Models
{
    public class MeasurementPoint : INotifyPropertyChanged
    {
        public int PointId { get; set; }
        public int DisplayId { get; set; }
        public double Xmm { get; set; }
        public double Ymm { get; set; }
        public double X { get; set; }
        public double Y { get; set; }
        public bool IsFixed { get; set; }

        private bool _isEvaluationPoint;
        public bool IsEvaluationPoint
        {
            get
            {
                return _isEvaluationPoint;
            }
            set
            {
                if (_isEvaluationPoint == value)
                {
                    return;
                }

                _isEvaluationPoint = value;
                OnPropertyChanged(nameof(IsEvaluationPoint));
            }
        }


        public Brush Color { get; set; }
        public Brush MarkerStrokeBrush { get; set; }
        public double MarkerStrokeThickness { get; set; }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}