using System.Windows.Media;
using SamplingLayoutOptimizer.Common;

namespace SamplingLayoutOptimizer.Models
{


    public class PointData : NotifyBase
    {
        private static readonly Brush MeasurementPointBrush = (Brush)new BrushConverter().ConvertFromString("#F0DA92");
        private static readonly Brush FixedPointBrush = (Brush)new BrushConverter().ConvertFromString("#F68410");
        private static readonly Brush EvaluationPointBrush = (Brush)new BrushConverter().ConvertFromString("#C8C800");
        private static readonly Brush DefaultStrokeBrush = (Brush)new BrushConverter().ConvertFromString("#6B7A8C");

        private int _pointId;
        public int PointId
        {
            get
            {
                return _pointId;
            }
            set
            {
                if (_pointId == value)
                    return;

                _pointId = value;
                OnPropertyChanged("PointId");
            }
        }

        private double _xmm;
        public double Xmm
        {
            get
            {
                return _xmm;
            }
            set
            {
                if (_xmm == value)
                    return;

                _xmm = value;
                OnPropertyChanged("Xmm");
            }
        }

        private double _ymm;
        public double Ymm
        {
            get
            {
                return _ymm;
            }
            set
            {
                if (_ymm == value)
                    return;

                _ymm = value;
                OnPropertyChanged("Ymm");
            }
        }

        private double _x;
        public double X
        {
            get
            {
                return _x;
            }
            set
            {
                if (_x == value)
                    return;

                _x = value;
                OnPropertyChanged("X");
            }
        }

        private double _y;
        public double Y
        {
            get
            {
                return _y;
            }
            set
            {
                if (_y == value)
                    return;

                _y = value;
                OnPropertyChanged("Y");
            }
        }

        private bool _isFixed;
        public bool IsFixed
        {
            get
            {
                return _isFixed;
            }
            set
            {
                if (_isFixed == value)
                    return;

                _isFixed = value;
                OnPropertyChanged("IsFixed");
                OnPropertyChanged("FixedLabel");
                OnPropertyChanged("Color");
                OnPropertyChanged("MarkerStrokeBrush");
                OnPropertyChanged("MarkerStrokeThickness");
            }
        }

        public string FixedLabel
        {
            get
            {
                return IsFixed ? "F" : string.Empty;
            }
        }

        public string EvaluationLabel
        {
            get
            {
                return IsEvaluationPoint ? "E" : string.Empty;
            }
        }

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
                    return;

                _isEvaluationPoint = value;
                OnPropertyChanged("IsEvaluationPoint");
                OnPropertyChanged("IsSelected");
                OnPropertyChanged("EvaluationLabel");
                OnPropertyChanged("Color");
                OnPropertyChanged("MarkerStrokeBrush");
                OnPropertyChanged("MarkerStrokeThickness");
            }
        }

        public bool IsSelected
        {
            get
            {
                return _isEvaluationPoint;
            }
            set
            {
                IsEvaluationPoint = value;
            }
        }

        public double Value
        {
            get;
            set;
        }

        public Brush Color
        {
            get
            {
                if (IsFixed && !IsEvaluationPoint)
                    return FixedPointBrush;

                return IsEvaluationPoint ? EvaluationPointBrush : MeasurementPointBrush;
            }
        }

        public Brush MarkerStrokeBrush
        {
            get
            {
                return IsFixed ? FixedPointBrush : DefaultStrokeBrush;
            }
        }

        public double MarkerStrokeThickness
        {
            get
            {
                return IsFixed ? 2.6 : 1.4;
            }
        }
    }
}
