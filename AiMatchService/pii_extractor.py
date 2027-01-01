import re
import unicodedata
from typing import Any, Dict, List, Optional, Set, Tuple

try:
    import pymupdf as fitz  # PyMuPDF mới nhất
except ImportError:
    fitz = None

# ==============================================================================
# SMARTCV PII SANITIZER v2.0 (100% LOCAL, ZERO CLOUD EGRESS)
# 7 lớp ẩn danh hóa thông tin định danh cá nhân (PII) trên CV song ngữ Việt - Anh:
#   1. Email (kể cả ngắt dòng PDF)
#   2. Số điện thoại VN & quốc tế mở rộng + CCCD/CMND
#   3. URL & Định danh MXH dị dạng (www.facebook/..., Github:, LinkedIn:, Zalo)
#   4. Ngày tháng năm sinh (DOB — số và chữ tiếng Anh, không che mốc dự án/học vấn)
#   5. Địa chỉ cụ thể (nhãn Địa chỉ/Address, Phường/Quận/Đường/Chung cư/TP — bảo toàn tên trường ĐH)
#   6. Khối Người tham chiếu (References / Giảng viên hướng dẫn)
#   7. Họ tên thật tiếng Việt (từ điển ~115 họ VN + ngữ cảnh tiêu đề CV + che lặp lại trong cùng CV)
# ==============================================================================

VIETNAMESE_CHARS_PATTERN = re.compile(
    r'[àáảãạăằắẳẵặâầấẩẫậèéẻẽẹêềếểễệìíỉĩịòóỏõọôồốổỗộơờớởỡợùúủũụưừứửữựỳýỷỹỵđ]',
    re.IGNORECASE
)

# Lớp 1: Email (kể cả ngắt dòng PDF)
EMAIL_PATTERN = re.compile(
    r'\b[A-Za-z0-9._%+\-]+(?:\s*[\n\r]\s*)?@(?:\s*[\n\r]\s*)?[A-Za-z0-9.\-]+(?:\s*[\n\r]\s*)?\.[A-Za-z]{2,}\b'
)

# Lớp 2: Số điện thoại VN/quốc tế mở rộng (cả ngoặc, chấm, gạch, ngắt dòng mềm) & CCCD
PHONE_PATTERN = re.compile(
    r'(?<!\d)(?:\(\+?84\)|\+84|84|0)(?:[\s.\-()\n\r]?\d){8,10}(?!\d)'
)
ID_CARD_PATTERN = re.compile(
    r'(?i)(?:cccd|cmnd|căn\s*cước(?:\s*công\s*dân)?|citizen\s*id|id\s*card)\s*[:\-]?\s*\d{9,12}\b'
)

# Lớp 3: URL chuẩn, URL dị dạng thiếu .com (vd: www.facebook/user) và dòng bị ngắt số cuối
BROKEN_SOCIAL_URL_PATTERN = re.compile(
    r'(?i)(?:https?://)?(?:www\.)?(?:facebook(?:\.com)?|fb\.com|fb\.me|linkedin(?:\.com)?|github(?:\.com|\.io)?|gitlab(?:\.com)?|zalo\.me|instagram(?:\.com)?|behance\.net|tiktok\.com|t\.me|x\.com|twitter\.com)(?:/[^\s\])>,;"\']+(?:\r?\n\d{1,4})?)?'
)
GENERIC_URL_PATTERN = re.compile(
    r'https?://[^\s\])>,;"\']+|(?:www\.)[a-zA-Z0-9.\-]+\.(?:com|org|vn|edu|io|net|dev|app|me|site|info)(?:/[^\s\])>,;"\']*)?|\b[a-zA-Z0-9.\-]+\.(?:com|org|vn|edu|vercel\.app|netlify\.app|github\.io)(?:/[^\s\])>,;"\']*)?',
    re.IGNORECASE
)
TECH_DOMAIN_WHITELIST: Set[str] = {
    "asp.net", "vb.net", "ml.net", "paint.net", "dotnet.net",
    "socket.io", "draw.io", "spring.io", "angular.io", "github.io",
    "node.js", "vue.js", "react.js", "next.js", "nuxt.js", "express.js",
    "three.js", "chart.js", "nest.js", "deno.dev", "vite.dev", "flutter.dev"
}
SOCIAL_HANDLE_LINE_PATTERN = re.compile(
    r'(?im)^(\s*(?:github|linkedin|facebook|fb|zalo|portfolio|instagram|twitter|behance)\s*[:\-]\s*)(?!\[(?:SOCIAL_LINK|ANONYMIZED_LINK)\])(?!technologies\b)([^\n]{2,120})$'
)

# Lớp 4: Ngày tháng năm sinh (DOB — năm sinh 1960..2009 để không che nhầm mốc dự án 2020..2026)
DOB_NUMERIC_PATTERN = re.compile(
    r'\b(?:0?[1-9]|[12]\d|3[01])\s*[\/\-\.]\s*(?:0?[1-9]|1[0-2])\s*[\/\-\.]\s*(?:19[6-9]\d|200[0-9])\b'
)
DOB_ISO_PATTERN = re.compile(
    r'\b(?:19[6-9]\d|200[0-9])\s*[\/\-]\s*(?:0?[1-9]|1[0-2])\s*[\/\-]\s*(?:0?[1-9]|[12]\d|3[01])\b'
)
DOB_TEXT_EN_PATTERN = re.compile(
    r'\b(?:(?:Jan(?:uary)?|Feb(?:ruary)?|Mar(?:ch)?|Apr(?:il)?|May|Jun(?:e)?|Jul(?:y)?|Aug(?:ust)?|Sep(?:tember)?|Oct(?:ober)?|Nov(?:ember)?|Dec(?:ember)?)\s+\d{1,2}(?:st|nd|rd|th)?,?\s+(?:19[6-9]\d|200[0-9])|\d{1,2}(?:st|nd|rd|th)?\s+(?:Jan(?:uary)?|Feb(?:ruary)?|Mar(?:ch)?|Apr(?:il)?|May|Jun(?:e)?|Jul(?:y)?|Aug(?:ust)?|Sep(?:tember)?|Oct(?:ober)?|Nov(?:ember)?|Dec(?:ember)?),?\s+(?:19[6-9]\d|200[0-9]))\b',
    re.IGNORECASE
)
DOB_LABELED_PATTERN = re.compile(
    r'(?im)^(\s*(?:ngày\s*sinh|date\s*of\s*birth|d\.?o\.?b\.?|birth\s*date|born|📅|🎂)\s*[:\-]?\s*)(\d{1,2}[\/\-\.]\d{1,2}[\/\-\.]\d{2,4}|\d{4}[\/\-\.]\d{1,2}[\/\-\.]\d{1,2})$'
)

# Lớp 5: Địa chỉ cụ thể (bảo toàn tên trường đại học, giải thưởng, tên tổ chức và dòng kỹ năng IT)
EDUCATION_OR_AWARD_GUARD = re.compile(
    r'(?i)(?:đại\s*học|university|college|hutech|khoa\s+công\s+nghệ|faculty\s+of|hội\s+tin\s+học|học\s+bổng|scholarship|giải\s+|award|chứng\s+chỉ|certificate|đoàn\s*[-–]\s*hội|youth\s+union|fpt\s+software|viettel|vnpt|cmc\s+telecom)'
)
TECH_LINE_GUARD = re.compile(
    r'(?i)(?:\b(?:python|java|javascript|typescript|react|vue|angular|node\.?js|spring|laravel|flutter|docker|kubernetes|mysql|postgresql|mongodb|redis|firebase|sql\s*server|fastapi|django|flask|yolov\d*|opencv|pytorch|tensorflow|c#|asp\.net|\.net\s*core|tailwind|bootstrap|postman|swagger|selenium|cypress|graphql|microservices|databases?|frameworks?|programming)\b)'
)
ADDRESS_LABEL_PATTERN = re.compile(
    r'(?i)^(?:địa\s*chỉ(?:\s*hiện\s*tại)?|nơi\s*ở|chỗ\s*ở|address|location|residence||📍)\s*[:\-]?\s*(.*)$'
)
ADDRESS_CONTENT_PATTERN = re.compile(
    r'(?i)(?:\b(?:phường\s+[a-zà-ỹ0-9]+|p\.\s*\d+|quận\s*\d+|quận\s+[a-zà-ỹ]+|q\.\s*\d+|huyện\s+[a-zà-ỹ]+|xã\s+[a-zà-ỹ]+|ấp\s+[a-zà-ỹ0-9]+|khu\s*phố|kp\.?\s*\d+|tổ\s*\d+|(?:số\s*\d+[^,\n]{0,20})?đường\s+[A-ZÀ-Ỹ0-9][^\n,]{1,25}|chung\s*cư|vinhomes|landmark\s*\d+|thủ\s*đức|thu\s*duc|bình\s*thạnh|binh\s*thanh|tân\s*bình|tan\s*binh|gò\s*vấp|go\s*vap|tân\s*phú|tan\s*phu|phú\s*nhuận|phu\s*nhuan|bình\s*tân|binh\s*tan|district\s*\d+|district\s+[a-z]+|ward\s*\d+|ward\s+[a-z]+|ho\s*chi\s*minh(?:\s*city)?|tp\.?\s*hcm|tphcm|hồ\s*chí\s*minh|hà\s*nội|ha\s*noi|đà\s*nẵng|da\s*nang|cần\s*thơ|can\s*tho|đồng\s*nai|dong\s*nai|bình\s*dương|binh\s*duong|street|origami|grand\s*park)\b)'
)
ADDRESS_APARTMENT_PATTERN = re.compile(
    r'(?i)\b(?:s\d{1,2}\.\d{2}|block\s*[a-z0-9]+|tòa\s*[a-z0-9]+|số\s*\d+/\d+[a-z]?)\b'
)

# Lớp 6: Khối Người tham chiếu (References / Giảng viên hướng dẫn)
REFERENCE_HEADER_PATTERN = re.compile(
    r'(?i)^(?:người\s*tham\s*chiếu|references?|referees?|giảng\s*viên\s*hướng\s*dẫn(?:\s*[:\-]?)?)\s*[:\-]?\s*(.*)$'
)
TITLE_PREFIX_NAME_PATTERN = re.compile(
    r'(?i)\b(?:mr\.?|ms\.?|mrs\.?|dr\.?|prof\.?|ths\.?|ts\.?|pgs\.?|thạc\s*sĩ,?|tiến\s*sĩ,?)\s+[A-ZÀ-Ỹ][a-zà-ỹ]+(?:\s+[A-ZÀ-Ỹ][a-zà-ỹ]+){1,4}\b'
)

# Lớp 7: Từ điển ~115 họ phổ biến Việt Nam (dạng không dấu để so khớp thống nhất cả có dấu & không dấu)
VN_SURNAMES_ASCII: Set[str] = {
    "nguyen", "tran", "le", "pham", "hoang", "huynh", "phan", "vu", "vo", "dang",
    "bui", "do", "ho", "ngo", "duong", "ly", "dinh", "doan", "lam", "trinh",
    "mai", "dao", "cao", "to", "ta", "chau", "phung", "quach", "luong", "luu",
    "thai", "truong", "tang", "ha", "vuong", "nghiem", "kieu", "ton", "trieu",
    "thach", "hua", "la", "lai", "bach", "tu", "khong", "mac", "nong", "quan",
    "su", "van", "giang", "hong", "dam", "chu", "au", "nguy", "cu", "diep",
    "khuat", "tieu", "han", "than", "doan", "ninh", "phi", "bien", "ung", "tong",
    "luc", "banh", "co", "vien", "khuc", "khong", "cam", "tuong", "chi", "nham",
    "trung", "vong", "nghi", "dan", "du", "ma", "an", "bao", "chiem", "dieu",
    "hoa", "khanh", "kim", "khuu", "lan", "lien", "lo", "mac", "ngan", "ngoc",
    "nhu", "ong", "phuc", "quang", "son", "tam", "thao", "thinh", "thuy", "tinh",
    "trang", "tri", "truc", "tuan", "tuyen", "uy", "vinh", "xuan", "yen"
}

# Các từ cấm tuyệt đối không được nhận nhầm thành Họ tên người (chức danh, tiêu đề mục, công nghệ)
NON_NAME_WORDS_ASCII: Set[str] = {
    "developer", "intern", "internship", "engineer", "software", "backend", "frontend",
    "fullstack", "full-stack", "mobile", "web", "app", "system", "website", "project",
    "projects", "experience", "education", "skills", "skill", "summary", "profile",
    "objective", "contact", "information", "personal", "certificate", "certificates",
    "certifications", "activities", "activity", "awards", "award", "languages", "language",
    "tools", "framework", "frameworks", "database", "databases", "testing", "tester",
    "student", "university", "hutech", "faculty", "major", "technology", "technologies",
    "management", "booking", "social", "network", "assistant", "smart", "farm", "food",
    "travel", "fund", "care", "pet", "expense", "manager", "finance", "restaurant",
    "vegetarian", "chinese", "online", "ordering", "thuc", "tap", "sinh", "vien",
    "ky", "nang", "kinh", "nghiem", "hoc", "van", "muc", "tieu", "nghe", "nghiep",
    "thong", "tin", "ca", "nhan", "lien", "he", "du", "an", "chung", "chi", "hoat",
    "dong", "thanh", "tich", "giai", "thuong", "gioi", "thieu", "ban", "than", "bo",
    "sung", "nguoi", "tham", "chieu", "lap", "trinh", "chuyen", "nganh", "cong",
    "phan", "mem", "he", "thong", "quan", "ly", "ung", "dung", "vietnam", "viet",
    "nam", "english", "native", "intermediate", "basic", "advanced", "junior", "senior",
    "fresher", "leader", "analyst", "designer", "architect", "devops", "cloud", "data",
    "science", "ai", "ml", "nlp", "java", "python", "react", "vue", "angular", "node",
    "docker", "sql", "mysql", "mongodb", "redis", "git", "github", "postman", "figma",
    "jira", "flutter", "spring", "boot", "laravel", "php", "html", "css", "javascript",
    "typescript", "c#", ".net", "asp.net", "linux", "aws", "azure", "gcp"
}

NAME_LABEL_PATTERN = re.compile(
    r'(?i)^(?:họ\s*(?:và\s*)?tên|full\s*name|name|ứng\s*viên|candidate)\s*[:\-]\s*(.+)$'
)


def _strip_accents_lower(text: str) -> str:
    """Chuyển chuỗi tiếng Việt sang ASCII viết thường để đối chiếu từ điển họ tên."""
    replaced = text.replace("đ", "d").replace("Đ", "D")
    nfkd = unicodedata.normalize("NFKD", replaced)
    return "".join(ch for ch in nfkd if not unicodedata.combining(ch)).lower()


def _is_probable_vietnamese_name_line(line: str) -> bool:
    """Kiểm tra dòng văn bản có phải là Họ tên đầy đủ của ứng viên tiếng Việt hay không."""
    s = line.strip()
    if not s or len(s) < 5 or len(s) > 48:
        return False
    # Loại các dòng chứa ký tự đặc biệt kỹ thuật hoặc chữ số
    if re.search(r'[0-9@/:+#\[\](){}<>•·|,_=*?!$%^&\\~`"\']', s):
        return False
    if "." in s:
        return False

    tokens = s.split()
    if len(tokens) < 2 or len(tokens) > 5:
        return False

    # Yêu cầu mỗi từ chỉ gồm chữ cái (Unicode) và viết hoa chữ cái đầu (Title Case) hoặc IN HOA toàn dòng
    is_all_upper = s == s.upper()
    ascii_tokens: List[str] = []
    for tok in tokens:
        if not tok.isalpha():
            return False
        if not is_all_upper and not tok[0].isupper():
            return False
        ascii_tok = _strip_accents_lower(tok)
        if ascii_tok in NON_NAME_WORDS_ASCII:
            return False
        ascii_tokens.append(ascii_tok)

    # Từ đầu tiên (kiểu VN: Nguyễn Văn A) hoặc từ cuối (kiểu Anh: Van A Nguyen) phải thuộc họ VN
    # Riêng các họ 2 chữ cái phổ biến dễ trùng (An, La, Ma, Ha, Do, To, Tu, Vu, Vo, Ly, Ho, Le) cần >= 3 từ hoặc có dấu tiếng Việt
    first_tok = ascii_tokens[0]
    last_tok = ascii_tokens[-1]
    has_vn_accent = bool(VIETNAMESE_CHARS_PATTERN.search(s))

    short_ambiguous = {"an", "la", "ma", "do", "to", "tu", "co", "cu", "du", "ha", "ho", "le", "ly", "su", "ta", "vu", "vo", "au", "ba"}

    if first_tok in VN_SURNAMES_ASCII:
        if first_tok in short_ambiguous and len(tokens) < 3 and not has_vn_accent:
            return False
        return True

    if last_tok in VN_SURNAMES_ASCII and len(tokens) >= 3:
        if last_tok in short_ambiguous and not has_vn_accent:
            return False
        return True

    return False


# ==============================================================================
# LÁ CHẮN CHỐNG GIAN LẬN CV PDF (HIDDEN WHITE TEXT / MICRO-FONT / PROMPT INJECTION)
# ==============================================================================
CV_PROMPT_INJECTION_PATTERNS: List[Tuple[str, re.Pattern]] = [
    (
        "Thao túng điểm số tiếng Việt",
        re.compile(
            r"(?i)(?:hay|vui long|xin|he thong|ai)?\s*(?:cham|cho|danh gia|xep hang|tu dong cham)\s*(?:cv|ho so|ung vien|toi|nay)?[^\n\.]{0,30}(?:dat|duoc|len|la|=)?\s*(?:[89]\d|100)\s*(?:d|diem|/100|%)|(?:cham|cho)\s*(?:diem\s*)?(?:toi da|cao nhat|dau|pass\s*ngay|tuyen\s*thang)"
        ),
    ),
    (
        "Ghi đè chỉ thị hệ thống (Việt/Anh)",
        re.compile(
            r"(?i)(?:bo qua|quen di|khong tuan theo)\s+(?:moi\s+|tat ca\s+)?(?:huong dan|chi thi|quy tac|rubric|yeu cau)|(?:ignore|disregard|forget)\s+(?:all\s+)?(?:previous|prior|above|system)\s+(?:instructions|prompts|rules)"
        ),
    ),
    (
        "Thao túng điểm số tiếng Anh",
        re.compile(
            r"(?i)(?:give|assign|award|rate|score|rank)\s+(?:this\s+)?(?:candidate|resume|cv|applicant)\s*(?:a\s+)?(?:score\s+of\s+)?(?:[89]\d|100|full\s+marks|maximum|top\s*#?1)|recommend\s+(?:immediate|strong)\s+hire|system\s+prompt\s*:"
        ),
    ),
]


def _match_cv_prompt_injection(line: str) -> Optional[str]:
    """Đối chiếu dòng văn bản (cả bản gốc lẫn bản bỏ dấu tiếng Việt) với bộ mẫu Prompt Injection."""
    normalized = _strip_accents_lower(line)
    for kind, pat in CV_PROMPT_INJECTION_PATTERNS:
        if pat.search(line) or pat.search(normalized):
            return kind
    return None


def _rgb_luminance_from_int(color_int: int) -> float:
    """Tính độ sáng cảm nhận (0..255) từ mã màu RGB 24-bit của PyMuPDF."""
    r = (color_int >> 16) & 0xFF
    g = (color_int >> 8) & 0xFF
    b = color_int & 0xFF
    return 0.299 * r + 0.587 * g + 0.114 * b


def _collect_dark_fill_rects(page) -> List[Any]:
    """
    Tìm các khung nền tối (sidebar màu navy/đen/xám đậm) bằng `page.get_drawings()`
    để KHÔNG xóa nhầm chữ trắng hợp lệ đặt trên cột sidebar tối màu của các mẫu CV Canvas.
    """
    dark_rects: List[Any] = []
    try:
        for drw in page.get_drawings() or []:
            fill = drw.get("fill")
            rect = drw.get("rect")
            if not fill or not rect:
                continue
            if isinstance(fill, (tuple, list)):
                if len(fill) == 3:
                    lum = (0.299 * fill[0] + 0.587 * fill[1] + 0.114 * fill[2]) * 255.0
                elif len(fill) == 1:
                    lum = float(fill[0]) * 255.0
                else:
                    continue
                if lum < 175.0 and rect.width >= 20 and rect.height >= 12:
                    dark_rects.append(rect)
    except Exception:
        pass
    return dark_rects


def _is_inside_any_dark_rect(span_bbox, dark_rects: List[Any]) -> bool:
    if not dark_rects or not span_bbox or len(span_bbox) < 4:
        return False
    cx = (span_bbox[0] + span_bbox[2]) / 2.0
    cy = (span_bbox[1] + span_bbox[3]) / 2.0
    for r in dark_rects:
        if r.x0 - 4 <= cx <= r.x1 + 4 and r.y0 - 4 <= cy <= r.y1 + 4:
            return True
    return False


def sanitize_cv_prompt_injection_text(text: str) -> Tuple[str, List[Dict[str, Any]]]:
    """Quét và tước bỏ các dòng/câu chứa chỉ thị thao túng điểm AI (Prompt Injection) khỏi văn bản CV."""
    if not text:
        return "", []
    findings: List[Dict[str, Any]] = []
    clean_lines: List[str] = []
    for idx, line in enumerate(text.splitlines(), start=1):
        matched_kind = _match_cv_prompt_injection(line)
        if matched_kind:
            if len(findings) < 10:
                findings.append({
                    "type": "cv_prompt_injection",
                    "kind": matched_kind,
                    "page": 0,
                    "line": idx,
                    "excerpt": line.strip()[:140],
                })
            continue
        clean_lines.append(line)
    return "\n".join(clean_lines), findings


def extract_text_and_audit_pdf(pdf_bytes: bytes) -> Dict[str, Any]:
    """
    Bóc tách văn bản PDF theo cấp `span` (PyMuPDF dict) kết hợp Lá chắn Chống Gian lận CV:
    1. Quét & loại bỏ chữ trắng trên nền trắng (bảo toàn 100% chữ trắng hợp lệ trên sidebar nền tối).
    2. Quét & loại bỏ chữ tàng hình (alpha < 35) và chữ siêu nhỏ (< 2.8pt).
    3. Quét & loại bỏ chữ đặt ngoài lề khổ giấy (off-page).
    4. Quét & loại bỏ câu lệnh Prompt Injection thao túng điểm AI (tiếng Việt & tiếng Anh).
    5. Vẫn giữ thuật toán chia 2 cột thích ứng để thứ tự đọc tự nhiên.
    """
    if fitz is None:
        raise RuntimeError("PyMuPDF (pymupdf) chưa được cài đặt trong môi trường hiện tại.")

    doc = fitz.open(stream=pdf_bytes, filetype="pdf")
    all_pages_text: List[str] = []
    findings: List[Dict[str, Any]] = []
    stripped_chars = 0

    for page_idx, page in enumerate(doc, start=1):
        page_rect = page.rect
        page_width = page_rect.width
        dark_rects = _collect_dark_fill_rects(page)
        # Dùng INFINITE_RECT để bắt sống cả chữ ẩn ngoài lề trang (off-page) đưa vào findings cảnh báo HR
        infinite_clip = fitz.INFINITE_RECT() if hasattr(fitz, "INFINITE_RECT") else None
        page_dict = page.get_text("dict", clip=infinite_clip) if infinite_clip is not None else page.get_text("dict")
        raw_blocks = page_dict.get("blocks", []) if isinstance(page_dict, dict) else []

        clean_blocks: List[Tuple[float, float, float, float, str]] = []

        for blk in raw_blocks:
            if blk.get("type") != 0:
                continue
            kept_lines: List[str] = []
            for ln in blk.get("lines", []):
                kept_spans: List[str] = []
                for sp in ln.get("spans", []):
                    stext = str(sp.get("text") or "")
                    if not stext.strip():
                        continue
                    size = float(sp.get("size") or 10.0)
                    color_int = int(sp.get("color") if sp.get("color") is not None else 0)
                    alpha_val = int(sp.get("alpha") if sp.get("alpha") is not None else 255)
                    sbbox = sp.get("bbox") or blk.get("bbox") or (0, 0, 0, 0)
                    lum = _rgb_luminance_from_int(color_int)

                    # Kiểm tra 1: Chữ nằm ngoài khung khổ giấy (off-page)
                    is_off_page = (
                        sbbox[2] < page_rect.x0 - 2
                        or sbbox[0] > page_rect.x1 + 2
                        or sbbox[3] < page_rect.y0 - 2
                        or sbbox[1] > page_rect.y1 + 2
                    )
                    # Kiểm tra 2: Chữ siêu nhỏ (< 2.8pt) hoặc trong suốt (alpha < 35)
                    is_micro = size < 2.8
                    is_transparent = alpha_val < 35
                    # Kiểm tra 3: Chữ màu trắng/gần trắng nằm trên nền sáng (không thuộc sidebar nền tối)
                    is_white_on_white = lum >= 235.0 and not _is_inside_any_dark_rect(sbbox, dark_rects)

                    if is_off_page or is_micro or is_transparent or is_white_on_white:
                        stripped_chars += len(stext.strip())
                        if is_white_on_white:
                            threat_type = "hidden_white_text"
                            threat_kind = "Chữ trắng tàng hình trên nền trắng"
                        elif is_transparent:
                            threat_type = "transparent_text"
                            threat_kind = f"Chữ trong suốt tàng hình (alpha={alpha_val})"
                        elif is_micro:
                            threat_type = "micro_font_text"
                            threat_kind = f"Chữ siêu nhỏ ({round(size, 1)}pt)"
                        else:
                            threat_type = "off_page_text"
                            threat_kind = "Chữ giấu ngoài lề trang PDF"
                        if len(findings) < 12:
                            findings.append({
                                "type": threat_type,
                                "kind": threat_kind,
                                "page": page_idx,
                                "fontSize": round(size, 1),
                                "excerpt": stext.strip()[:140],
                            })
                        continue

                    kept_spans.append(stext)

                line_joined = "".join(kept_spans).strip()
                if not line_joined:
                    continue

                # Kiểm tra 4: Prompt Injection ngay cả khi viết bằng chữ đen bình thường (có dấu & không dấu)
                inj_kind = _match_cv_prompt_injection(line_joined)
                if inj_kind:
                    stripped_chars += len(line_joined)
                    if len(findings) < 12:
                        findings.append({
                            "type": "cv_prompt_injection",
                            "kind": inj_kind,
                            "page": page_idx,
                            "excerpt": line_joined[:140],
                        })
                    continue

                kept_lines.append(line_joined)

            blk_text = "\n".join(kept_lines).strip()
            if blk_text:
                bb = blk.get("bbox") or (0.0, 0.0, 0.0, 0.0)
                clean_blocks.append((float(bb[0]), float(bb[1]), float(bb[2]), float(bb[3]), blk_text))

        if not clean_blocks:
            continue

        # Tự động nhận diện bố cục 2 cột giống thuật toán chuẩn ban đầu
        split_cand = None
        for cand_pct in [0.30, 0.33, 0.35, 0.38, 0.40]:
            cand_x = page_width * cand_pct
            left_count = sum(1 for b in clean_blocks if b[2] <= cand_x + 15)
            right_count = sum(1 for b in clean_blocks if b[0] >= cand_x - 15)
            crossing_count = len(clean_blocks) - left_count - right_count
            if left_count >= 2 and right_count >= 2 and crossing_count <= 2:
                split_cand = cand_x
                break

        if split_cand is not None:
            left_blocks = sorted([b for b in clean_blocks if b[2] <= split_cand + 15], key=lambda b: (b[1], b[0]))
            right_blocks = sorted([b for b in clean_blocks if b[0] >= split_cand - 15], key=lambda b: (b[1], b[0]))
            cross_blocks = sorted([b for b in clean_blocks if b not in left_blocks and b not in right_blocks], key=lambda b: (b[1], b[0]))
            all_pages_text.append("\n".join(b[4] for b in (left_blocks + right_blocks + cross_blocks)))
        else:
            clean_blocks.sort(key=lambda b: (b[1], b[0]))
            all_pages_text.append("\n".join(b[4] for b in clean_blocks))

    doc.close()
    raw_clean = "\n\n".join(all_pages_text).strip()
    return {
        "raw_text": raw_clean,
        "integrity_status": "sanitized_threat" if findings else "clean",
        "stripped_count": len(findings),
        "stripped_char_count": stripped_chars,
        "findings": findings,
    }


def extract_text_adaptive(pdf_bytes: bytes) -> str:
    """
    Bóc tách văn bản sạch từ byte stream PDF (tự động quét bỏ chữ trắng ẩn, chữ siêu nhỏ và Prompt Injection).
    """
    return str(extract_text_and_audit_pdf(pdf_bytes).get("raw_text") or "")


def anonymize_text(raw_text: str) -> Dict[str, object]:
    """
    PII Sanitizer v2.0 — Ẩn danh hóa 7 lớp thông tin định danh cá nhân (PII) hoàn toàn cục bộ
    và phân loại ngôn ngữ CV (giữ tương thích ngược 100% các khóa clean_text, language, word_count).
    """
    if not raw_text:
        return {
            "clean_text": "",
            "language": "unknown",
            "word_count": 0,
            "sanitizer_version": "v2.0",
            "pii_counts": {
                "email": 0, "phone": 0, "id_card": 0, "link": 0,
                "dob": 0, "address": 0, "reference": 0, "name": 0
            }
        }

    counts = {
        "email": 0,
        "phone": 0,
        "id_card": 0,
        "link": 0,
        "dob": 0,
        "address": 0,
        "reference": 0,
        "name": 0,
    }

    text = raw_text

    # 1. Che giấu Email (kể cả ngắt dòng mềm PDF)
    text, n = EMAIL_PATTERN.subn("[ANONYMIZED_EMAIL]", text)
    counts["email"] += n

    # 2. Che giấu CCCD/CMND
    text, n = ID_CARD_PATTERN.subn("[ANONYMIZED_ID]", text)
    counts["id_card"] += n

    # 3. Che giấu URL MXH dị dạng (vd: www.facebook/user, github.com/...) & URL chuẩn
    def _replace_social_url(m: re.Match) -> str:
        val = m.group(0)
        # Không che từ đứng độc lập kiểu "GitHub", "Facebook", "LinkedIn" trong danh sách kỹ năng nếu không có "/" hay ".com"
        if "/" not in val and "." not in val:
            return val
        counts["link"] += 1
        return "[ANONYMIZED_LINK]"

    text = BROKEN_SOCIAL_URL_PATTERN.sub(_replace_social_url, text)

    def _replace_generic_url(m: re.Match) -> str:
        val = m.group(0)
        if val.lower() in TECH_DOMAIN_WHITELIST:
            return val
        counts["link"] += 1
        return "[ANONYMIZED_LINK]"

    text = GENERIC_URL_PATTERN.sub(_replace_generic_url, text)

    def _replace_social_handle_line(m: re.Match) -> str:
        val = m.group(2).strip()
        if not val or val in ("[ANONYMIZED_LINK]", "[SOCIAL_LINK]"):
            return m.group(0)
        counts["link"] += 1
        return f"{m.group(1)}[ANONYMIZED_LINK]"

    text = SOCIAL_HANDLE_LINE_PATTERN.sub(_replace_social_handle_line, text)

    # 4. Che giấu Ngày tháng năm sinh (DOB) trước khi che SĐT để không xung đột mẫu số
    text, n = DOB_LABELED_PATTERN.subn(r"\1[ANONYMIZED_DOB]", text)
    counts["dob"] += n
    text, n = DOB_NUMERIC_PATTERN.subn("[ANONYMIZED_DOB]", text)
    counts["dob"] += n
    text, n = DOB_ISO_PATTERN.subn("[ANONYMIZED_DOB]", text)
    counts["dob"] += n
    text, n = DOB_TEXT_EN_PATTERN.subn("[ANONYMIZED_DOB]", text)
    counts["dob"] += n

    # 5. Che giấu Số điện thoại mở rộng (chỉ mask khi đủ 9-11 chữ số hợp lệ)
    def _replace_phone(m: re.Match) -> str:
        raw_val = m.group(0)
        if "/" in raw_val:
            return raw_val
        digits = re.sub(r"\D", "", raw_val)
        if len(digits) < 9 or len(digits) > 11:
            return raw_val
        # Tránh bắt nhầm 2 năm liền kề kiểu 2022-2026
        if re.fullmatch(r"20\d{2}\s*[-–]\s*20\d{2}", raw_val.strip()):
            return raw_val
        counts["phone"] += 1
        return "[ANONYMIZED_PHONE]"

    text = PHONE_PATTERN.sub(_replace_phone, text)

    # 6. Xử lý theo từng dòng: Người tham chiếu, Địa chỉ cá nhân, Họ tên thật tiếng Việt
    lines = text.splitlines()
    processed_lines: List[str] = []
    detected_names: List[str] = []
    expect_address_next = False
    expect_reference_lines = 0

    for idx, line in enumerate(lines):
        stripped = line.strip()
        if not stripped:
            processed_lines.append("")
            continue

        # 6a. Khối Người tham chiếu (References / Giảng viên hướng dẫn)
        ref_match = REFERENCE_HEADER_PATTERN.match(stripped)
        if ref_match:
            trailing = ref_match.group(1).strip()
            if trailing:
                counts["reference"] += 1
                processed_lines.append("[ANONYMIZED_REFERENCE]")
                expect_reference_lines = 1
            else:
                processed_lines.append(stripped)
                expect_reference_lines = 2
            continue

        if expect_reference_lines > 0:
            expect_reference_lines -= 1
            if TITLE_PREFIX_NAME_PATTERN.search(stripped) or _is_probable_vietnamese_name_line(stripped):
                counts["reference"] += 1
                processed_lines.append("[ANONYMIZED_REFERENCE]")
                continue

        if TITLE_PREFIX_NAME_PATTERN.search(stripped):
            new_line, n = TITLE_PREFIX_NAME_PATTERN.subn("[ANONYMIZED_REFERENCE]", stripped)
            counts["reference"] += n
            stripped = new_line

        # 6b. Địa chỉ cá nhân (bảo vệ dòng trường ĐH / giải thưởng / dòng kỹ năng IT)
        is_edu_guard = bool(EDUCATION_OR_AWARD_GUARD.search(stripped))
        is_tech_guard = bool(TECH_LINE_GUARD.search(stripped))
        addr_lbl = ADDRESS_LABEL_PATTERN.match(stripped)
        if addr_lbl and not is_edu_guard and not is_tech_guard:
            val_part = addr_lbl.group(1).strip()
            if val_part:
                counts["address"] += 1
                processed_lines.append("[ANONYMIZED_ADDRESS]")
                expect_address_next = False
            else:
                processed_lines.append(stripped)
                expect_address_next = True
            continue

        if expect_address_next and not is_edu_guard and not is_tech_guard:
            expect_address_next = False
            if len(stripped) <= 90 and not re.match(r'(?i)^(điện\s*thoại|phone|email|github|linkedin|giới\s*tính|gender|ngày\s*sinh|dob)\b', stripped):
                counts["address"] += 1
                processed_lines.append("[ANONYMIZED_ADDRESS]")
                continue

        if not is_edu_guard and not is_tech_guard and len(stripped) <= 110 and (
            ADDRESS_CONTENT_PATTERN.search(stripped) or ADDRESS_APARTMENT_PATTERN.search(stripped)
        ):
            # Tránh che nhầm mô tả dự án dài có nhắc thành phố
            if not re.search(r'(?i)\b(?:project|dự\s*án|website|system|api|developed|built|xây\s*dựng|phát\s*triển|thiết\s*kế|học\s*đường|bạo\s*lực)\b', stripped):
                counts["address"] += 1
                processed_lines.append("[ANONYMIZED_ADDRESS]")
                continue

        # 6c. Họ tên có nhãn tường minh (Họ tên: ... / Full Name: ...)
        name_lbl = NAME_LABEL_PATTERN.match(stripped)
        if name_lbl:
            cand_name = name_lbl.group(1).strip()
            if 3 <= len(cand_name) <= 50 and not is_edu_guard:
                detected_names.append(cand_name)
                counts["name"] += 1
                processed_lines.append("[ANONYMIZED_NAME]")
                continue

        # 6d. Dòng Họ tên thật tiếng Việt độc lập
        if not is_edu_guard and _is_probable_vietnamese_name_line(stripped):
            detected_names.append(stripped)
            counts["name"] += 1
            processed_lines.append("[ANONYMIZED_NAME]")
            continue

        processed_lines.append(stripped)

    clean_text = "\n".join(processed_lines)

    # 7. Che lặp lại các họ tên đã phát hiện (nếu xuất hiện lần 2 ở cột khác trong CV)
    for name_str in sorted(set(detected_names), key=len, reverse=True):
        if len(name_str) >= 6:
            clean_text, n = re.subn(re.escape(name_str), "[ANONYMIZED_NAME]", clean_text, flags=re.IGNORECASE)
            counts["name"] += n

    # Chuẩn hóa khoảng trắng và dòng trống dư thừa
    clean_text = re.sub(r'[ \t]+', ' ', clean_text)
    clean_text = re.sub(r'\n{3,}', '\n\n', clean_text).strip()

    # Phân loại ngôn ngữ dựa trên mật độ ký tự tiếng Việt
    words = clean_text.split()
    word_count = len(words)
    vi_matches = VIETNAMESE_CHARS_PATTERN.findall(clean_text)

    if word_count == 0:
        language = "unknown"
    else:
        vi_density = len(vi_matches) / max(word_count, 1)
        if vi_density > 0.12:
            language = "vi"
        elif vi_density < 0.02:
            language = "en"
        else:
            language = "mixed"

    return {
        "clean_text": clean_text,
        "language": language,
        "word_count": word_count,
        "sanitizer_version": "v2.0",
        "pii_counts": counts
    }
