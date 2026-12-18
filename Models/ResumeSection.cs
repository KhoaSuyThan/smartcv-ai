using System.ComponentModel.DataAnnotations;
namespace DoAnCS.Models {
    public class ResumeSection {
        [Key]
        public int SectionID { get; set; }
        public int ResumeID { get; set; }
        public Resume Resume { get; set; } = null!;
        public string SectionType { get; set; } = string.Empty;
        public string ContentJSON { get; set; } = string.Empty;
        public int SortOrder { get; set; }
    }
}