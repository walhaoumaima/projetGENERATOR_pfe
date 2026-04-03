namespace OLAPGenerator.Models
{
    public class CubeRequest
    {
        public string CubeName { get; set; }
        public string FactTable { get; set; }
        public List<MeasureRequest> Measures { get; set; }
        public List<DimensionRequest> Dimensions { get; set; }
    }

    public class MeasureRequest
    {
        public string Name { get; set; }
        public string Column { get; set; }
        public string Aggregation { get; set; } // "Sum", "Average", "Count", etc.
    }

    public class DimensionRequest
    {
        public string Name { get; set; }
        public List<string> Attributes { get; set; }
    }
}