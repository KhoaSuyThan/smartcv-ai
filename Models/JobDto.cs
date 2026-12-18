namespace DoAnCS.Models;

public class JobDto
{
    public string job_id { get; set; } = string.Empty;
    public string employer_name { get; set; } = string.Empty;
    public string employer_logo { get; set; } = string.Empty;
    public string job_title { get; set; } = string.Empty;
    public string job_description { get; set; } = string.Empty;
    public string job_city { get; set; } = string.Empty;
    public string job_employment_type { get; set; } = string.Empty;
    public string job_apply_link { get; set; } = string.Empty;
    public string job_salary { get; set; } = string.Empty;
    public string job_requirements { get; set; } = string.Empty;
    public DateTime? job_deadline { get; set; }
    public DateTime job_created_at { get; set; }
    public List<string> job_highlights { get; set; } = new List<string>();
}
