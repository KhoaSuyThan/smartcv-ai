"""
Bộ Sinh Câu hỏi Live Code / Săn lỗi Đột biến Tất định (`Repo-Derived AST Mutation Generator`)
và Phân tích Văn phong Mã nguồn Xuyên Repo (`Cross-Repo Stylometry`) cho SmartCV AI:
- Nhận các đoạn mã thực thi (`topSnippets`) đã trích từ chính GitHub/GitLab của ứng viên tại Commit SHA.
- Tiêm ngầm đúng 1 lỗi logic / bảo mật tinh vi theo 6 luật Mutation Testing chuẩn:
  1. logical_op_flip (&& <-> ||, and <-> or)
  2. security_flag_flip (bỏ [Authorize] / đảo kiểm tra quyền)
  3. relational_boundary_flip (== <-> !=, >= <-> <, <= <-> >)
  4. null_or_guard_bypass (đảo điều kiện kiểm tra null / None / rỗng)
  5. async_await_drop (gỡ await trước lệnh gọi bất đồng bộ)
  6. sign_or_expiry_flip (đổi dấu + <-> - trên phép tính thời hạn / tiền / chiết khấu)
- Giữ nguyên đáp án gốc 100% tất định (`bugLine`, `originalLine`, `mutatedLine`, 4 lựa chọn hậu quả).
"""
from __future__ import annotations

import hashlib
import re
from typing import Any, Dict, List, Optional, Sequence


def _detect_lang(file_path: str) -> str:
    p = (file_path or "").lower()
    if p.endswith(".py"):
        return "python"
    if p.endswith(".cs"):
        return "csharp"
    if p.endswith((".ts", ".tsx")):
        return "typescript"
    if p.endswith((".js", ".jsx", ".mjs")):
        return "javascript"
    if p.endswith((".java", ".kt")):
        return "java"
    if p.endswith(".php"):
        return "php"
    if p.endswith(".go"):
        return "go"
    if p.endswith(".dart"):
        return "dart"
    if p.endswith(".sql"):
        return "sql"
    return "code"


def _is_comment_or_import(line: str) -> bool:
    s = line.strip()
    if not s:
        return True
    if s.startswith(("//", "#", "/*", "*", "--", "import ", "from ", "using ", "package ")):
        return True
    return False


def _try_mutate_line(line: str, lang: str) -> Optional[Dict[str, Any]]:
    """
    Thử áp dụng 1 trong 6 luật đột biến có ý nghĩa nghiệp vụ cao lên 1 dòng mã thực thi.
    Trả về dict mô tả bản đột biến, giải thích và bộ 4 phương án trắc nghiệm hậu quả/cách sửa.
    """
    if _is_comment_or_import(line):
        return None
    stripped = line.strip()
    if len(stripped) < 6 or len(stripped) > 160:
        return None

    # Luật 1: Đảo toán tử logic (&& <-> || hoặc Python and <-> or) trong câu điều kiện
    if re.search(r"\bif\b|\bwhile\b|\breturn\b", stripped):
        if "&&" in line:
            mutated = line.replace("&&", "||", 1)
            return {
                "mutationKind": "logical_op_flip",
                "mutatedLine": mutated,
                "correctOption": "Đổi sai toán tử logic (`&&` thành `||`), khiến nhánh điều kiện khớp quá rộng và bỏ lọt trường hợp lỗi/dữ liệu không hợp lệ.",
                "distractors": [
                    "Thiếu dấu chấm phẩy kết thúc câu lệnh gây lỗi biên dịch ngay lập tức.",
                    "Biến được khai báo sai kiểu dữ liệu dẫn tới lỗi ép kiểu khi khởi tạo ứng dụng.",
                    "Vòng lặp vô hạn do không cập nhật biến đếm sau mỗi bước xử lý.",
                ],
                "explanation": f"Bản gốc tại commit SHA dùng toán tử `&&` (đồng thời thỏa mãn). Việc đổi sang `||` làm sai logic rẽ nhánh. Dòng đúng: `{stripped}`.",
            }
        if "||" in line:
            mutated = line.replace("||", "&&", 1)
            return {
                "mutationKind": "logical_op_flip",
                "mutatedLine": mutated,
                "correctOption": "Đổi sai toán tử logic (`||` thành `&&`), làm điều kiện kiểm tra/chặn lỗi bị siết sai hoặc gây lỗi truy cập thuộc tính trên đối tượng null.",
                "distractors": [
                    "Gây rò rỉ bộ nhớ do không đóng kết nối cơ sở dữ liệu sau khi truy vấn.",
                    "Sai tên hàm chuẩn của thư viện nên chương trình không thể biên dịch.",
                    "Sai cú pháp khai báo mảng khiến chỉ số bắt đầu từ 1 thay vì 0.",
                ],
                "explanation": f"Bản gốc dùng `||` (chỉ cần 1 điều kiện đúng để rẽ nhánh/chặn sớm). Đổi thành `&&` làm điều kiện guard mất tác dụng. Dòng đúng: `{stripped}`.",
            }
        if lang == "python" and re.search(r"\band\b", line):
            mutated = re.sub(r"\band\b", "or", line, count=1)
            return {
                "mutationKind": "logical_op_flip",
                "mutatedLine": mutated,
                "correctOption": "Đảo sai toán tử logic Python (`and` thành `or`), làm điều kiện rẽ nhánh lỏng lẻo và chấp nhận cả đầu vào không hợp lệ.",
                "distractors": [
                    "Lỗi thụt lề IndentationError khiến trình thông dịch Python không chạy được tệp.",
                    "Gọi sai phương thức bất đồng bộ gây khóa luồng sự kiện (event loop).",
                    "Thiếu từ khóa `self` trong danh sách tham số của hàm.",
                ],
                "explanation": f"Bản gốc dùng `and` để bắt buộc thỏa cả 2 vế. Dòng đúng: `{stripped}`.",
            }

    # Luật 2: Gỡ bảo vệ quyền / xác thực ([Authorize] hoặc @login_required)
    if re.match(r"^\s*\[Authorize(?:\([^\)]*\))?\]\s*$", line):
        mutated = re.sub(r"\[Authorize(?:\([^\)]*\))?\]", "[AllowAnonymous]", line)
        return {
            "mutationKind": "security_flag_flip",
            "mutatedLine": mutated,
            "correctOption": "Lỗ hổng bảo mật phân quyền: thay `[Authorize]` bằng `[AllowAnonymous]` khiến người dùng chưa đăng nhập vẫn gọi được endpoint nhạy cảm.",
            "distractors": [
                "Sai đường dẫn Route HTTP khiến API luôn trả về mã lỗi 404 Not Found.",
                "Chưa cấu hình CORS nên trình duyệt chặn phản hồi JSON từ máy chủ.",
                "Thiếu tham số phân trang nên câu truy vấn trả về quá nhiều bản ghi.",
            ],
            "explanation": f"Bản gốc yêu cầu xác thực `{stripped}` trước khi thực thi action. Đổi sang `[AllowAnonymous]` tạo lỗ hổng truy cập trái phép.",
        }

    # Luật 3 & 4: Đảo kiểm tra null / guard / điều kiện so sánh (== <-> !=, <= <-> >, >= <-> <)
    if re.search(r"\bif\b", stripped):
        for orig_op, bad_op, kind_name, desc in (
            ("== null", "!= null", "null_or_guard_bypass", "Đảo ngược kiểm tra `null` (`== null` thành `!= null`), dẫn đến trả lỗi khi dữ liệu hợp lệ và gây NullReferenceException khi dữ liệu bị rỗng."),
            ("!= null", "== null", "null_or_guard_bypass", "Đảo ngược kiểm tra `!= null` thành `== null`, khiến nhánh xử lý chạy đúng lúc đối tượng đang rỗng và gây crash hệ thống."),
            ("is None", "is not None", "null_or_guard_bypass", "Đảo ngược kiểm tra `is None` thành `is not None`, làm sai nhánh kiểm tra dữ liệu rỗng và gây lỗi AttributeError/TypeError."),
            ("===", "!==", "relational_boundary_flip", "Đảo ngược toán tử so sánh nghiêm ngặt (`===` thành `!==`), làm đảo lộn toàn bộ luồng rẽ nhánh nghiệp vụ."),
            ("==", "!=", "relational_boundary_flip", "Đảo ngược phép so sánh bằng (`==` thành `!=`), làm điều kiện rẽ nhánh chạy ngược hoàn toàn so với thiết kế gốc."),
            ("<=", ">", "relational_boundary_flip", "Đảo sai điều kiện biên (`<=` thành `>`), khiến hệ thống bỏ sót các đầu vào không hợp lệ (ví dụ ID <= 0 hoặc hết hạn)."),
            (">=", "<", "relational_boundary_flip", "Đảo sai điều kiện biên (`>=` thành `<`), làm ngưỡng kiểm tra bị ngược hoàn toàn."),
        ):
            if orig_op in line:
                mutated = line.replace(orig_op, bad_op, 1)
                return {
                    "mutationKind": kind_name,
                    "mutatedLine": mutated,
                    "correctOption": desc,
                    "distractors": [
                        "Tạo vòng lặp đệ quy vô tận gây tràn ngăn xếp (StackOverflowException).",
                        "Sai bảng mã UTF-8 làm lỗi hiển thị tiếng Việt ở dữ liệu đầu ra.",
                        "Quên đăng ký Dependency Injection trong tệp khởi chạy dịch vụ.",
                    ],
                    "explanation": f"Điều kiện gốc là `{orig_op}` nhưng bị đột biến thành `{bad_op}`. Dòng gốc: `{stripped}`.",
                }

    # Luật 5: Gỡ từ khóa `await` trên lệnh bất đồng bộ
    if re.search(r"\bawait\s+[A-Za-z_]", line) and not stripped.startswith("return await"):
        mutated = re.sub(r"\bawait\s+", "", line, count=1)
        return {
            "mutationKind": "async_await_drop",
            "mutatedLine": mutated,
            "correctOption": "Thiếu từ khóa `await` trước tác vụ bất đồng bộ, khiến biến nhận về Task/Promise thay vì kết quả thật hoặc thao tác ghi/truy vấn chạy không đồng bộ gây race condition.",
            "distractors": [
                "Khai báo thừa biến cục bộ không dùng tới làm tăng dung lượng tệp biên dịch.",
                "Sai kiểu khóa ngoại trong câu lệnh SQL tạo bảng dữ liệu.",
                "Hàm không có giá trị trả về nên trình duyệt tự động chuyển hướng sang trang 500.",
            ],
            "explanation": f"Bản gốc dùng `await` để chờ tác vụ bất đồng bộ hoàn tất trước khi xử lý tiếp. Dòng gốc: `{stripped}`.",
        }

    # Luật 6: Đổi dấu phép tính thời hạn / tiền / giảm giá (AddMinutes(30) -> AddMinutes(-30), total - discount -> total + discount)
    m_add = re.search(r"(AddMinutes|AddHours|AddDays|AddSeconds)\(\s*(\d+)\s*\)", line)
    if m_add:
        fn_name, num = m_add.group(1), m_add.group(2)
        mutated = line.replace(f"{fn_name}({num})", f"{fn_name}(-{num})", 1)
        return {
            "mutationKind": "sign_or_expiry_flip",
            "mutatedLine": mutated,
            "correctOption": f"Đổi sai dấu thời hạn (`{fn_name}({num})` thành `-{num}`), khiến token/phiên hết hạn ngay tại thời điểm vừa tạo.",
            "distractors": [
                "Sai thuật toán băm mật khẩu khiến không thể giải mã chuỗi cấu hình.",
                "Cấp phát mảng kích thước âm gây lỗi OutOfMemoryException.",
                "Chưa thiết lập tiêu đề Content-Type: application/json cho yêu cầu HTTP.",
            ],
            "explanation": f"Thời hạn gốc cộng dương `+{num}` nhưng bị đổi thành `-{num}`, làm đối tượng hết hạn tức thì. Dòng gốc: `{stripped}`.",
        }

    if re.search(r"\b(?:total|amount|price|balance|score)\s*-\s*[A-Za-z0-9_]+", line, re.IGNORECASE):
        mutated = re.sub(r"(\b(?:total|amount|price|balance|score)\s*)-\s*", r"\1+ ", line, count=1, flags=re.IGNORECASE)
        return {
            "mutationKind": "sign_or_expiry_flip",
            "mutatedLine": mutated,
            "correctOption": "Sai dấu toán học (`-` bị đổi thành `+`), làm tính sai kết quả nghiệp vụ (ví dụ cộng dồn thay vì trừ chiết khấu/số dư).",
            "distractors": [
                "Lỗi chia cho 0 khi tham số đầu vào chưa được khởi tạo.",
                "Sai kiểu sắp xếp tăng dần/giảm dần của danh sách trả về.",
                "Mất kết nối tới bộ nhớ đệm Redis khi truy xuất khóa.",
            ],
            "explanation": f"Phép toán gốc dùng phép trừ `-` nhưng bị đột biến thành `+`. Dòng gốc: `{stripped}`.",
        }

    return None


def generate_live_code_mutations(
    top_snippets: Sequence[Dict[str, Any]],
    max_challenges: int = 2,
) -> List[Dict[str, Any]]:
    """
    Sinh tối đa `max_challenges` bài thi Live Code / Săn lỗi Đột biến từ chính các đoạn mã thực thi
    trên kho GitHub/GitLab của ứng viên (100% tất định, đáp án chuẩn từ Commit SHA gốc).
    """
    challenges: List[Dict[str, Any]] = []
    used_files = set()

    for sn in top_snippets or []:
        if len(challenges) >= max_challenges:
            break
        code = str(sn.get("snippet") or "")
        file_path = str(sn.get("filePath") or "")
        if not code.strip() or not file_path or file_path in used_files:
            continue

        lang = _detect_lang(file_path)
        lines = code.splitlines()
        if len(lines) < 3:
            continue

        chosen_idx = -1
        mutation_info: Optional[Dict[str, Any]] = None
        for idx, raw_line in enumerate(lines):
            res = _try_mutate_line(raw_line, lang)
            if res is not None:
                chosen_idx = idx
                mutation_info = res
                break

        if chosen_idx < 0 or mutation_info is None:
            continue

        used_files.add(file_path)
        mutated_lines = list(lines)
        original_line = lines[chosen_idx]
        mutated_lines[chosen_idx] = mutation_info["mutatedLine"]

        # Xáo trộn vị trí đáp án đúng một cách tất định theo hash (tránh lúc nào cũng là đáp án A)
        seed_hex = hashlib.sha256(f"{file_path}:{chosen_idx}:{original_line}".encode("utf-8")).hexdigest()
        correct_pos = int(seed_hex[:2], 16) % 4
        options = list(mutation_info["distractors"][:3])
        options.insert(correct_pos, mutation_info["correctOption"])

        start_line = int(sn.get("startLine") or 1)
        abs_bug_line = start_line + chosen_idx
        symbol = str(sn.get("symbolName") or file_path.rsplit("/", 1)[-1])
        repo = str(sn.get("repo") or "")
        sha_short = str(sn.get("commitShaShort") or "")
        skill = str(sn.get("matchedSkill") or "Mã nghiệp vụ cốt lõi")

        challenges.append({
            "id": f"gitmut_{seed_hex[:10]}",
            "title": f"Săn lỗi & Vá mã nguồn thật: {symbol} ({file_path.rsplit('/', 1)[-1]})",
            "repo": repo,
            "commitShaShort": sha_short,
            "filePath": file_path,
            "symbolName": symbol,
            "lineRange": str(sn.get("lineRange") or f"L{start_line}-L{start_line + len(lines) - 1}"),
            "matchedSkill": skill,
            "language": lang,
            "blobUrl": str(sn.get("blobUrl") or ""),
            "mutationKind": mutation_info["mutationKind"],
            "prompt": (
                f"Đoạn mã dưới đây được trích từ chính hàm `{symbol}` trong kho `{repo}` (@{sha_short}), "
                f"nhưng hệ thống đã tiêm ngầm đúng 1 lỗi logic/bảo mật. "
                f"Hãy chọn đúng số dòng bị sai, chọn hậu quả/nguyên nhân đúng và viết lại dòng code sửa chuẩn."
            ),
            "startLineNumber": start_line,
            "codeLines": mutated_lines,
            "bugLine": chosen_idx + 1,           # 1-indexed trong codeLines để khớp BugHunt UI
            "absoluteBugLine": abs_bug_line,      # Số dòng thực trên tệp GitHub
            "originalLine": original_line.strip(),
            "mutatedLine": mutation_info["mutatedLine"].strip(),
            "options": options,
            "correctOptionIndex": correct_pos,
            "explanation": mutation_info["explanation"],
        })

    return challenges


# Các cụm comment tiếng Anh mang văn phong giải thích từng dòng hiển nhiên thường gặp ở mã sinh tự động
AI_BOILERPLATE_COMMENT_RE = re.compile(
    r"(?i)^\s*(?://|#)\s*(?:import\s+(?:necessary|required)|initialize\s+the|define\s+(?:a|the)\s+(?:function|class|route)|return\s+the\s+(?:result|response)|check\s+if\s+the|handle\s+the\s+error|create\s+a\s+new\s+instance|loop\s+through|set\s+up\s+the)\b"
)


def compute_stylometry_metrics(files: Sequence[Dict[str, Any]], chunks: Sequence[Dict[str, Any]]) -> Dict[str, Any]:
    """
    Tính đặc trưng văn phong mã nguồn (`Cross-Repo Stylometry`) hoàn toàn định lượng (0 token):
    - Tỷ lệ dòng comment / dòng code, tỷ lệ comment kiểu giải thích từng dòng hiển nhiên.
    - Độ dài hàm trung bình, tỷ lệ quy ước đặt tên biến (`camelCase` vs `snake_case`).
    - So sánh độ lệch văn phong giữa các repo của cùng một chủ tài khoản.
    """
    per_repo_acc: Dict[str, Dict[str, Any]] = {}

    for f in files or []:
        repo = str(f.get("repo") or "").strip()
        path = str(f.get("path") or "").lower()
        content = str(f.get("content") or "")
        if not repo or not content.strip():
            continue
        if path.endswith((".json", ".yml", ".yaml", ".xml", ".csproj", ".md", ".lock", ".txt")):
            continue

        acc = per_repo_acc.setdefault(repo, {
            "codeLines": 0,
            "commentLines": 0,
            "boilerplateComments": 0,
            "camelCount": 0,
            "snakeCount": 0,
            "funcLengths": [],
        })

        for raw in content.splitlines():
            s = raw.strip()
            if not s:
                continue
            if s.startswith(("//", "#", "/*", "*")):
                acc["commentLines"] += 1
                if AI_BOILERPLATE_COMMENT_RE.match(s):
                    acc["boilerplateComments"] += 1
            else:
                acc["codeLines"] += 1
                acc["camelCount"] += len(re.findall(r"\b[a-z]+[A-Z][A-Za-z0-9]*\b", s))
                acc["snakeCount"] += len(re.findall(r"\b[a-z]+_[a-z0-9_]+\b", s))

    for ch in chunks or []:
        repo = str(ch.get("repo") or "").strip()
        if repo in per_repo_acc and ch.get("role") == "execution":
            ln = int(ch.get("execLines") or 0)
            if ln > 0:
                per_repo_acc[repo]["funcLengths"].append(ln)

    repo_profiles: List[Dict[str, Any]] = []
    for repo, acc in per_repo_acc.items():
        total_non_empty = max(1, acc["codeLines"] + acc["commentLines"])
        comment_pct = round(acc["commentLines"] * 100.0 / total_non_empty, 1)
        boiler_pct = round(acc["boilerplateComments"] * 100.0 / max(1, acc["commentLines"]), 1) if acc["commentLines"] > 0 else 0.0
        avg_fn = round(sum(acc["funcLengths"]) / len(acc["funcLengths"]), 1) if acc["funcLengths"] else 0.0
        tot_id = max(1, acc["camelCount"] + acc["snakeCount"])
        camel_ratio = acc["camelCount"] / tot_id
        naming = "camelCase" if camel_ratio >= 0.7 else ("snake_case" if camel_ratio <= 0.3 else "mixed")

        repo_profiles.append({
            "repo": repo,
            "commentDensityPct": comment_pct,
            "boilerplateCommentPct": boiler_pct,
            "avgFuncLines": avg_fn,
            "namingStyle": naming,
        })

    style_shift_detected = False
    style_note = "Chưa đủ từ 2 kho mã có tệp thực thi để so sánh độ nhất quán văn phong xuyên repo."
    if len(repo_profiles) >= 2:
        densities = [p["commentDensityPct"] for p in repo_profiles]
        spread = round(max(densities) - min(densities), 1)
        high_boiler = any(p["boilerplateCommentPct"] >= 35.0 and p["commentDensityPct"] >= 18.0 for p in repo_profiles)
        if spread >= 20.0 or high_boiler:
            style_shift_detected = True
            style_note = (
                f"Phát hiện độ lệch mật độ chú thích giữa các repo ({min(densities)}% – {max(densities)}%) "
                f"hoặc mật độ chú thích kiểu mô tả từng dòng cao — khuyến nghị xác minh bằng câu hỏi Live Code."
            )
        else:
            style_note = f"Văn phong mã nguồn tương đối nhất quán trên {len(repo_profiles)} kho mã (mật độ chú thích {min(densities)}% – {max(densities)}%)."
    elif len(repo_profiles) == 1:
        p0 = repo_profiles[0]
        if p0["boilerplateCommentPct"] >= 35.0 and p0["commentDensityPct"] >= 18.0:
            style_shift_detected = True
            style_note = f"Mật độ chú thích mô tả từng dòng cao ({p0['commentDensityPct']}%, {p0['boilerplateCommentPct']}% mẫu chuẩn) — nên kiểm chứng trực tiếp bằng bài Live Code."
        else:
            style_note = f"Văn phong ổn định ({p0['namingStyle']}, mật độ chú thích {p0['commentDensityPct']}%, trung bình {p0['avgFuncLines']} dòng/hàm)."

    return {
        "styleShiftDetected": style_shift_detected,
        "summaryNote": style_note,
        "repoProfiles": repo_profiles,
    }
