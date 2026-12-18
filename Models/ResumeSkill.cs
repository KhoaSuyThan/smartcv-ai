namespace DoAnCS.Models {
    public class ResumeSkill {
        public int ResumeID { get; set; }
        public Resume Resume { get; set; } = null!;
        public int SkillID { get; set; }
        public Skill Skill { get; set; } = null!;
        public string Proficiency { get; set; } = string.Empty;
    }
}