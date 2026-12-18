namespace DoAnCS.Models;

public class Company
{
    public int CompanyID { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? LogoUrl { get; set; }
    public string? Website { get; set; }
    public string? Description { get; set; }
    public string? Address { get; set; }
    public string? Industry { get; set; }
    public string? TaxCode { get; set; }
    // Chủ sở hữu công ty (HR tạo ban đầu) — chỉ chủ sở hữu hoặc Admin được sửa thông tin gốc & duyệt HR mới
    public int? OwnerUserID { get; set; }
    public virtual User? OwnerUser { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public virtual ICollection<User>? Users { get; set; }
    public virtual ICollection<Job>? Jobs { get; set; }
    public virtual ICollection<CompanyJoinRequest>? JoinRequests { get; set; }
    public virtual ICollection<CompanyReview>? Reviews { get; set; }
}
