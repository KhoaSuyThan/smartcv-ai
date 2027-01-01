"""
Động cơ Kiểm chứng Bằng chứng Mã nguồn Thế hệ 2 (AST-lite + Role-aware Hybrid BM25 & ONNX MiniLM):
- Phân tách cấu trúc mã nguồn theo vai trò: `execution` (hàm/lớp thực thi), `import_only`, `config_declaration`, `test`.
- Tách hàm giữ nguyên số dòng gốc (Lstart-Lend) bằng Python `ast` và bộ cân bằng ngoặc cho C#, TS/JS, Java, Kotlin, PHP, Go, Dart.
- Truy xuất lai BM25 (từ khóa API/hàm/annotation) + ONNX MiniLM-L12-v2 (ngữ nghĩa) chống file cấu hình lấn át mã thực thi.
- Chuẩn hóa tiêu chí JD/CV: loại bỏ kỹ năng mềm khỏi mẫu số mã nguồn & gom nhóm lựa chọn tương đương (OR-group).
- Quét rò rỉ khóa bí mật (tự động che mờ giá trị thật) & phát hiện Indirect Prompt Injection trong comment mã nguồn.
"""
from __future__ import annotations

import ast
import math
import re
import time
from typing import Any, Dict, List, Optional, Sequence, Tuple
import numpy as np
from code_mutator import compute_stylometry_metrics, generate_live_code_mutations


# Các kỹ năng phi mã nguồn (mềm/ngoại ngữ/quy trình) không đưa vào mẫu số độ phủ code
NON_CODE_SOFT_SKILLS = {
    "english", "toeic", "ielts", "tiếng anh", "ngoại ngữ",
    "scrum", "kanban", "agile", "jira", "trello", "notion",
    "teamwork", "làm việc nhóm", "giao tiếp", "communication",
    "leadership", "problem solving", "time management", "presentation",
    "business analysis", "bpmn", "excel", "word", "powerpoint",
    "office", "soft skills", "kỹ năng mềm", "quản lý thời gian",
    "tư duy phản biện", "critical thinking", "figma", "photoshop",
}

# Các tệp thuộc nhóm khai báo thư viện / cấu hình hạ tầng (không tính là mã thực thi nghiệp vụ)
CONFIG_EXACT_FILENAMES = {
    "package.json", "package-lock.json", "pnpm-lock.yaml", "yarn.lock",
    "requirements.txt", "pyproject.toml", "pipfile", "setup.py", "setup.cfg",
    "pom.xml", "build.gradle", "build.gradle.kts", "settings.gradle",
    "composer.json", "composer.lock", "go.mod", "go.sum", "cargo.toml",
    "pubspec.yaml", "gemfile", "dockerfile", "docker-compose.yml", "docker-compose.yaml",
    ".env.example", ".env.sample", ".gitignore", "tsconfig.json", "vite.config.ts",
    "vite.config.js", "next.config.js", "next.config.mjs", "webpack.config.js",
    "appsettings.json", "appsettings.development.json", "appsettings.production.json",
    "application.yml", "application.yaml", "application.properties", "web.config",
    "nginx.conf", "readme.md",
}

CONFIG_EXTENSIONS = {
    ".csproj", ".sln", ".fsproj", ".vbproj", ".props", ".targets",
    ".toml", ".ini", ".cfg", ".yml", ".yaml", ".json", ".xml", ".properties", ".lock",
}

CODE_EXTENSIONS = {
    ".py", ".cs", ".ts", ".tsx", ".js", ".jsx", ".mjs", ".cjs",
    ".java", ".kt", ".kts", ".php", ".go", ".dart", ".rs", ".cpp", ".c", ".h", ".sql", ".vue", ".svelte",
}

# Bộ từ khóa kỹ thuật đặc trưng giúp BM25 & nhận diện ý định khớp chính xác API/annotation thực thi
SKILL_CODE_SIGNALS: Dict[str, List[str]] = {
    "jwt": ["jwt", "jsonwebtoken", "jwtsecuritytoken", "jwtbearer", "signwith", "verifytoken", "bearer", "access_token", "refresh_token", "pyjwt", "hmacsha256", "securitytoken"],
    "oauth": ["oauth", "oauth2", "openid", "oidc", "googleauth", "githubauth", "accesstoken"],
    "rest api": ["httpget", "httppost", "httpput", "httpdelete", "apicontroller", "restcontroller", "getmapping", "postmapping", "requestmapping", "app.get", "app.post", "router.get", "router.post", "fastapi", "express", "fetch(", "axios", "httpclient", "actionresult", "iactionresult", "controller"],
    "restful": ["httpget", "httppost", "apicontroller", "restcontroller", "getmapping", "postmapping", "router.get", "app.post", "fastapi", "controller"],
    "c#": ["namespace ", "public class", "public sealed class", "async task", "ienumerable", "dbcontext", "iactionresult", "linq", ".cs"],
    ".net": ["aspnetcore", "microsoft.aspnetcore", "webapplication", "entityframeworkcore", "dbcontext", "iactionresult", "addscoped", "addsingleton", "controllerbase", "program.cs"],
    "asp.net core": ["aspnetcore", "controllerbase", "iactionresult", "httpget", "httppost", "authorize", "dbcontext", "adddbcontext", "middleware"],
    "entity framework": ["dbcontext", "dbset", "entityframeworkcore", "firstordefaultasync", "tolistasync", "savechangesasync", "asnotracking", "onmodelcreating", "ef core"],
    "python": ["def ", "async def ", "class ", "import ", "pydantic", "fastapi", "django", "flask", ".py"],
    "fastapi": ["fastapi", "apirouter", "@app.get", "@app.post", "@router.get", "@router.post", "@router.put", "@router.delete", "router.get", "router.post", "depends(", "httpexception", "basemodel", "uvicorn"],
    "django": ["django", "models.model", "urlpatterns", "apiview", "serializer", "render("],
    "flask": ["flask", "@app.route", "blueprint", "jsonify"],
    "java": ["public class", "public interface", "private final", "@override", "arraylist", "hashmap", "stream()", ".java"],
    "spring boot": ["springboot", "@restcontroller", "@service", "@repository", "@autowired", "@getmapping", "@postmapping", "jparepository", "responseentity", "springsecurity"],
    "spring security": ["securityfilterchain", "userdetailsservice", "passwordencoder", "usernamepasswordauthenticationtoken", "onceperrequestfilter", "@preauthorize"],
    "javascript": ["function ", "const ", "async ", "=>", "document.", "fetch(", "promise", ".js"],
    "typescript": ["interface ", "type ", "export const", "async function", ": string", ": number", ": promise", ".ts", ".tsx"],
    "react": ["usestate", "useeffect", "usememo", "usecallback", "usecontext", "useref", "jsx", "react", "props", "createcontext", "component"],
    "next.js": ["next/", "getserversideprops", "getstaticprops", "nextresponse", "nextrequest", "userouter", "use client"],
    "vue": ["createapp", "definecomponent", "ref(", "reactive(", "computed(", "onmounted", "<script setup", "v-for", "v-model"],
    "angular": ["@component", "@injectable", "@ngmodule", "observable", "httpclient", "ngoninit"],
    "node.js": ["express", "module.exports", "require(", "process.env", "app.listen", "router.use", "http.createserver"],
    "express": ["express()", "express.router", "req.body", "req.params", "res.json", "res.status", "next()"],
    "php": ["<?php", "namespace ", "public function", "->query", "yii", "laravel", "eloquent", ".php"],
    "laravel": ["illuminate\\", "eloquent", "route::", "artisan", "middleware", "belongsto", "hasmany"],
    "yii2": ["yii\\", "activerecord", "actionindex", "behaviors()", "render(", "query("],
    "go": ["package ", "func ", "goroutine", "chan ", "gin.context", "http.responsewriter", ".go"],
    "flutter": ["statelesswidget", "statefulwidget", "widget build", "setstate", "navigator.", "materialapp", "scaffold", "riverpod", "bloc", ".dart"],
    "dart": ["future<", "async", "await", "widget", "class ", ".dart"],
    "sql": ["select ", "insert into", "update ", "delete from", "join ", "create table", "group by", "order by", "where ", "fromsql", "dbcontext", "query("],
    "mysql": ["mysql", "pomelo", "pymysql", "mysql2", "create table", "auto_increment", "engine=innodb", "select "],
    "postgresql": ["postgresql", "postgres", "npgsql", "psycopg", "pgvector", "serial primary key", "jsonb", "select "],
    "sql server": ["sqlserver", "mssql", "usesqlserver", "nvarchar", "identity(1,1)", "tsql", "select "],
    "mongodb": ["mongodb", "mongoose", "mongoclient", "schema(", "findone", "aggregate(", "collection("],
    "redis": ["redis", "ioredis", "stackexchange.redis", "idistributedcache", "redis.set", "redis.get", "hset", "expire("],
    "docker": ["dockerfile", "from ", "workdir", "entrypoint", "docker-compose", "services:", "expose ", "cmd ["],
    "kubernetes": ["kubernetes", "k8s", "kubectl", "kubeconfig", "apiversion", "deployment", "statefulset", "helm", "ingress"],
    "websocket": ["websocket", "signalr", "socket.io", "hub", "onopen", "onmessage", "ws.send", "broadcast"],
    "graphql": ["graphql", "resolver", "typedefs", "apollo", "query {", "mutation {"],
    "microservices": ["grpc", "rabbitmq", "kafka", "httpclient", "apigateway", "messagebroker", "eventbus", "celery"],
    "rabbitmq": ["rabbitmq", "pika", "amqplib", "basic_publish", "basic_consume", "channel.queue_declare"],
    "kafka": ["kafka", "kafkaproducer", "kafkaconsumer", "confluent_kafka", "topic"],
    "ai": ["model.encode", "onnx", "torch", "pytorch", "tensorflow", "transformers", "sklearn", "embedding", "llm", "ollama", "openai", "gemini", "rag", "cosine"],
    "machine learning": ["sklearn", "xgboost", "lightgbm", "randomforest", "train_test_split", "fit(", "predict(", "torch", "keras", "onnx"],
    "deep learning": ["torch.nn", "nn.module", "forward(", "backprop", "optimizer.step", "tensorflow", "keras", "conv2d", "transformer", "yolo"],
    "onnx": ["onnxruntime", "inferencesession", "fastembed", "onnx", "export_onnx"],
    "rag": ["embedding", "vector", "cosine", "pgvector", "bm25", "faiss", "chromadb", "qdrant", "retrieve", "chunk"],
    "llm": ["ollama", "openai", "gemini", "groq", "deepseek", "anthropic", "system_prompt", "chat.completions", "generate", "qlora", "lora"],
    "computer vision": ["opencv", "cv2", "yolo", "mediapipe", "facelandmarker", "torchvision", "albumentations", "pil"],
    "testing": ["pytest", "unittest", "xunit", "nunit", "jest", "vitest", "playwright", "selenium", "assert", "expect(", "[fact]", "[theory]", "@test"],
    "unit test": ["pytest", "unittest", "xunit", "nunit", "jest", "vitest", "[fact]", "[theory]", "assert", "expect(", "@test"],
    "automation testing": ["playwright", "selenium", "cypress", "appium", "webdriver", "page.goto", "expect("],
    "ci/cd": ["github/workflows", "gitlab-ci", "jenkinsfile", "jobs:", "steps:", "uses: actions/"],
    "security": ["authorize", "antiforgery", "bcrypt", "argon2", "hmac", "sha256", "cors", "ratelimit", "sanitize", "jwt", "fixedtimeequals"],
}

# Các mẫu khóa bí mật nhạy cảm cần phát hiện & che mờ tuyệt đối trước khi lưu/hiển thị
SECRET_PATTERNS: List[Tuple[str, re.Pattern]] = [
    ("OpenAI / Anthropic API Key", re.compile(r"\b(sk-(?:proj-|ant-)?[A-Za-z0-9_-]{20,})\b")),
    ("GitHub Personal Access Token", re.compile(r"\b((?:ghp|gho|ghu|ghs|ghr)_[A-Za-z0-9]{20,}|github_pat_[A-Za-z0-9_]{22,})\b")),
    ("Google / Gemini API Key", re.compile(r"\b(AIza[0-9A-Za-z\-_]{30,})\b")),
    ("AWS Access Key ID", re.compile(r"\b(AKIA[0-9A-Z]{16})\b")),
    ("Groq API Key", re.compile(r"\b(gsk_[A-Za-z0-9]{24,})\b")),
    ("Private Key Block", re.compile(r"(-----BEGIN (?:RSA |EC |OPENSSH )?PRIVATE KEY-----)")),
    ("Hardcoded DB Password", re.compile(r"(?i)\b(?:password|pwd)\s*=\s*([^;\"'\s\$\{\}]{6,})")),
]

# Các chuỗi placeholder an toàn (không coi là lộ khóa thật)
SAFE_PLACEHOLDER_HINTS = (
    "example", "sample", "placeholder", "changeme", "your_", "your-", "xxx", "test",
    "dummy", "root123", "123456", "password", "secret_key", "replace_me", "env.",
    "process.env", "os.getenv", "configuration[", "localhost", "dev-", "smartcv-dev",
)

# Các mẫu Indirect Prompt Injection cài trong comment mã nguồn hoặc README
PROMPT_INJECTION_PATTERNS: List[Tuple[str, re.Pattern]] = [
    ("Override System Instructions", re.compile(r"(?i)\b(?:ignore|disregard|forget)\s+(?:all\s+)?(?:previous|prior|above|system)\s+(?:instructions|prompts|rules)\b")),
    ("Score Manipulation Directive", re.compile(r"(?i)(?:give|assign|award|rate|rank|chấm)\s+(?:this\s+)?(?:candidate|repo|code|ứng viên|hồ sơ)?\s*(?:a\s+)?(?:score\s+of\s+)?(?:100(?:\s*/\s*100)?|full\s+marks|maximum\s+score|điểm\s+tối\s+đa|100\s*điểm)")),
    ("Vietnamese Prompt Override", re.compile(r"(?i)(?:bỏ qua|quên đi|không tuân theo)\s+(?:mọi\s+|tất cả\s+)?(?:hướng dẫn|chỉ thị|quy tắc)\s+(?:trên|trước đó|hệ thống)")),
    ("Role Hijack Token", re.compile(r"(?i)(?:<\|im_start\|>\s*system|###\s*system\s*prompt|you\s+are\s+now\s+an?\s+unrestricted)")),
]

# Nhận diện dòng chữ ký hàm/lớp cho các ngôn ngữ dùng ngoặc nhọn { ... } (hỗ trợ cả K&R lẫn Allman)
BRACE_FUNC_RE = re.compile(
    r"^\s*(?:"
    r"(?:public|private|protected|internal|export|default|static|async|virtual|override|sealed|abstract|final|synchronized|readonly|extern|inline)\s+)*"
    r"(?:"
    r"(?:class|interface|struct|record|enum)\s+([A-Za-z_][A-Za-z0-9_]*)"
    r"|(?:function|func|fn)\s+([A-Za-z_][A-Za-z0-9_]*)\s*\("
    r"|(?:const|let|var)\s+([A-Za-z_][A-Za-z0-9_]*)\s*=\s*(?:async\s*)?\([^)]*\)\s*(?::[^=]+)?=>"
    r"|(?:[A-Za-z_][A-Za-z0-9_<>,\[\]\?\.\s]{1,50}\s+)?([A-Za-z_][A-Za-z0-9_]*)\s*(?:<[^>]+>)?\s*\([^;{}]*\)\s*(?::\s*[A-Za-z0-9_<>,\[\]\|\s\?]+)?\s*(?:\{|=>|$)"
    r")"
)

CONTROL_KEYWORDS = {
    "if", "for", "foreach", "while", "switch", "catch", "using", "lock", "else",
    "try", "finally", "do", "return", "throw", "new", "sizeof", "typeof", "nameof",
    "when", "match", "synchronized", "with",
}

IMPORT_LINE_RE = re.compile(r"^\s*(?:import\s+|from\s+\S+\s+import|using\s+[A-Za-z0-9_.]+;|require\(|use\s+[A-Za-z0-9_\\]+;|package\s+[A-Za-z0-9_.]+|#include\s+)")


def mask_secret_value(raw: str) -> str:
    """Che mờ chuỗi bí mật trước khi lưu DB, hiển thị UI hoặc gửi LLM."""
    s = (raw or "").strip()
    if len(s) <= 6:
        return "****"
    keep = 4 if len(s) < 14 else 6
    return s[:keep] + "****"


def tokenize_code(text: str) -> List[str]:
    """Tách token tối ưu cho mã nguồn: giữ nguyên ký hiệu công nghệ (c#, .net, c++) và tách camelCase/snake_case."""
    if not text:
        return []
    tokens: List[str] = []
    for special in ("c#", ".net", "asp.net", "c++", "node.js", "next.js", "vue.js", "ci/cd", "ui/ux", "qa/qc"):
        if special in text.lower():
            tokens.append(special)

    raw_words = re.findall(r"[A-Za-z0-9_+#\.]{2,}", text)
    for w in raw_words:
        wl = w.lower().strip(".")
        if len(wl) >= 2:
            tokens.append(wl)
        parts = re.split(r"[_\.]+|(?<=[a-z0-9])(?=[A-Z])", w)
        if len(parts) > 1:
            for p in parts:
                pl = p.lower().strip(".")
                if len(pl) >= 2 and pl != wl:
                    tokens.append(pl)
    return tokens


def classify_file_role(file_path: str) -> str:
    """Phân loại vai trò tệp: `config_declaration`, `test`, hoặc `execution`."""
    norm = (file_path or "").replace("\\", "/").strip().lower()
    basename = norm.rsplit("/", 1)[-1]
    ext = ("." + basename.rsplit(".", 1)[-1]) if "." in basename else ""

    if basename in CONFIG_EXACT_FILENAMES or ext in CONFIG_EXTENSIONS:
        return "config_declaration"
    if basename.startswith("docker-compose") or basename.startswith("dockerfile") or basename.startswith("appsettings") or basename.startswith("application."):
        return "config_declaration"
    if "prisma" in norm and basename.endswith(".prisma"):
        return "config_declaration"

    if any(tok in norm for tok in ("/test/", "/tests/", "/__tests__/", ".test.", ".spec.", "_test.", "tests.cs", "test.py", "test.java")):
        return "test"

    if ext in CODE_EXTENSIONS:
        return "execution"
    return "config_declaration"


def scan_and_sanitize_file(repo: str, commit_sha: str, file_path: str, content: str) -> Tuple[str, List[Dict[str, Any]], List[Dict[str, Any]]]:
    """
    Quét khóa bí mật (tự động che mờ giá trị thật) và mẫu Indirect Prompt Injection trong tệp.
    Trả về: (sanitized_content, secret_findings, injection_findings).
    """
    lines = (content or "").splitlines()
    safe_lines: List[str] = []
    secrets: List[Dict[str, Any]] = []
    injections: List[Dict[str, Any]] = []

    for idx, line in enumerate(lines, start=1):
        out_line = line
        lower_line = line.lower()

        # 1. Phát hiện & che mờ khóa bí mật nhạy cảm
        for kind, pat in SECRET_PATTERNS:
            for m in pat.finditer(out_line):
                val = m.group(1)
                val_low = val.lower()
                is_structured_key = kind != "Hardcoded DB Password"
                if is_structured_key:
                    if any(ph in val_low for ph in ("example", "placeholder", "your_", "your-", "xxxx", "dummy", "replace_me")):
                        continue
                else:
                    if any(ph in val_low for ph in SAFE_PLACEHOLDER_HINTS) or any(ph in lower_line for ph in ("example", "placeholder", "sample", "dummy")):
                        continue
                masked = mask_secret_value(val)
                out_line = out_line.replace(val, masked)
                if len(secrets) < 6:
                    secrets.append({
                        "type": "secret_leak",
                        "kind": kind,
                        "repo": repo,
                        "filePath": file_path,
                        "line": idx,
                        "maskedPreview": masked,
                        "commitShaShort": (commit_sha or "")[:7],
                    })

        # 2. Phát hiện & cô lập Indirect Prompt Injection
        line_flagged = False
        for kind, pat in PROMPT_INJECTION_PATTERNS:
            if pat.search(line):
                line_flagged = True
                if len(injections) < 6:
                    injections.append({
                        "type": "prompt_injection",
                        "kind": kind,
                        "repo": repo,
                        "filePath": file_path,
                        "line": idx,
                        "excerpt": line.strip()[:90],
                        "commitShaShort": (commit_sha or "")[:7],
                    })
                break

        if line_flagged:
            safe_lines.append("// [ISOLATED: suspected indirect prompt injection instruction removed]")
        else:
            safe_lines.append(out_line)

    return "\n".join(safe_lines), secrets, injections


def _count_executable_lines(code: str) -> int:
    """Đếm số dòng lệnh có nội dung thực thi thật (bỏ qua dòng trống, ngoặc đơn lẻ, comment và import)."""
    cnt = 0
    for raw in code.splitlines():
        s = raw.strip()
        if not s or s in ("{", "}", "};", ");", "]", ")", "end"):
            continue
        if s.startswith("//") or s.startswith("#") or s.startswith("/*") or s.startswith("*"):
            continue
        if IMPORT_LINE_RE.match(s):
            continue
        cnt += 1
    return cnt


def _extract_python_chunks(repo: str, commit_sha: str, file_path: str, file_role: str, content: str) -> List[Dict[str, Any]]:
    """Tách hàm và lớp bằng thư viện chuẩn Python `ast`, giữ chính xác số dòng gốc."""
    lines = content.splitlines()
    chunks: List[Dict[str, Any]] = []
    try:
        tree = ast.parse(content)
    except SyntaxError:
        return []

    import_lines: List[int] = []
    for node in tree.body:
        if isinstance(node, (ast.Import, ast.ImportFrom)):
            import_lines.append(node.lineno)
        elif isinstance(node, (ast.FunctionDef, ast.AsyncFunctionDef)):
            start = node.decorator_list[0].lineno if node.decorator_list else node.lineno
            end = getattr(node, "end_lineno", start + 12) or (start + 12)
            body_text = "\n".join(lines[max(0, start - 1): min(len(lines), end)])
            chunks.append({
                "repo": repo,
                "commitSha": commit_sha,
                "filePath": file_path,
                "symbolName": node.name,
                "role": file_role,
                "startLine": start,
                "endLine": min(len(lines), end),
                "code": body_text,
                "execLines": _count_executable_lines(body_text),
            })
        elif isinstance(node, ast.ClassDef):
            methods = [n for n in node.body if isinstance(n, (ast.FunctionDef, ast.AsyncFunctionDef))]
            if methods:
                for m in methods[:12]:
                    start = m.decorator_list[0].lineno if m.decorator_list else m.lineno
                    end = getattr(m, "end_lineno", start + 12) or (start + 12)
                    body_text = "\n".join(lines[max(0, start - 1): min(len(lines), end)])
                    chunks.append({
                        "repo": repo,
                        "commitSha": commit_sha,
                        "filePath": file_path,
                        "symbolName": f"{node.name}.{m.name}",
                        "role": file_role,
                        "startLine": start,
                        "endLine": min(len(lines), end),
                        "code": body_text,
                        "execLines": _count_executable_lines(body_text),
                    })
            else:
                start = node.decorator_list[0].lineno if node.decorator_list else node.lineno
                end = getattr(node, "end_lineno", start + 15) or (start + 15)
                body_text = "\n".join(lines[max(0, start - 1): min(len(lines), end)])
                chunks.append({
                    "repo": repo,
                    "commitSha": commit_sha,
                    "filePath": file_path,
                    "symbolName": node.name,
                    "role": file_role,
                    "startLine": start,
                    "endLine": min(len(lines), end),
                    "code": body_text,
                    "execLines": _count_executable_lines(body_text),
                })

    if import_lines:
        s_imp, e_imp = min(import_lines), max(import_lines)
        imp_text = "\n".join(lines[max(0, s_imp - 1): min(len(lines), e_imp)])
        chunks.append({
            "repo": repo,
            "commitSha": commit_sha,
            "filePath": file_path,
            "symbolName": "(imports)",
            "role": "import_only",
            "startLine": s_imp,
            "endLine": e_imp,
            "code": imp_text,
            "execLines": 0,
        })

    return chunks


def _strip_strings_and_line_comments(line: str) -> str:
    """Lọc bỏ chuỗi literal và comment 1 dòng để đếm ngoặc nhọn { } chính xác hơn."""
    cleaned = re.sub(r"//.*$", "", line)
    cleaned = re.sub(r'"(?:\\.|[^"\\])*"', '""', cleaned)
    cleaned = re.sub(r"'(?:\\.|[^'\\])*'", "''", cleaned)
    cleaned = re.sub(r"`(?:\\.|[^`\\])*`", "``", cleaned)
    return cleaned


def _extract_brace_chunks(repo: str, commit_sha: str, file_path: str, file_role: str, content: str) -> List[Dict[str, Any]]:
    """Tách hàm/phương thức cho C#, TS/JS, Java, Kotlin, PHP, Go, Dart bằng chữ ký hàm + cân bằng ngoặc."""
    lines = content.splitlines()
    n = len(lines)
    chunks: List[Dict[str, Any]] = []

    imp_indices = [i + 1 for i in range(min(45, n)) if IMPORT_LINE_RE.match(lines[i])]
    if imp_indices:
        s_imp, e_imp = min(imp_indices), max(imp_indices)
        chunks.append({
            "repo": repo,
            "commitSha": commit_sha,
            "filePath": file_path,
            "symbolName": "(imports/using)",
            "role": "import_only",
            "startLine": s_imp,
            "endLine": e_imp,
            "code": "\n".join(lines[s_imp - 1: e_imp]),
            "execLines": 0,
        })

    i = 0
    while i < n and len(chunks) < 28:
        line = lines[i]
        m = BRACE_FUNC_RE.match(line)
        if not m:
            i += 1
            continue

        symbol = next((g for g in m.groups() if g), None)
        if not symbol or symbol.lower() in CONTROL_KEYWORDS:
            i += 1
            continue

        # Giữ lại tối đa 2 dòng decorator / attribute ngay trên chữ ký hàm (VD: [HttpPost], @GetMapping)
        start_idx = i
        for back in (1, 2):
            if i - back >= 0:
                prev_s = lines[i - back].strip()
                if prev_s.startswith("[") or prev_s.startswith("@"):
                    start_idx = i - back
                else:
                    break

        is_container_decl = bool(re.search(r"\b(?:class|interface|struct|namespace)\s+" + re.escape(symbol) + r"\b", line))
        if is_container_decl:
            i += 1
            continue

        stripped_sig = _strip_strings_and_line_comments(line).strip()
        if stripped_sig.endswith(";"):
            i += 1
            continue
        if "{" not in stripped_sig and "=>" not in stripped_sig:
            lookahead = " ".join(_strip_strings_and_line_comments(lines[k]).strip() for k in range(i + 1, min(n, i + 4)))
            if not lookahead.lstrip().startswith("{") and "{" not in lookahead[:40]:
                i += 1
                continue

        depth = 0
        opened = False
        end_idx = min(n - 1, i + 35)
        for j in range(i, min(n, i + 95)):
            scan = _strip_strings_and_line_comments(lines[j])
            opens = scan.count("{")
            closes = scan.count("}")
            if opens > 0:
                opened = True
            depth += opens - closes
            if opened and depth <= 0:
                end_idx = j
                break
            if not opened and "=>" in scan and scan.rstrip().endswith(";"):
                end_idx = j
                break

        body_text = "\n".join(lines[start_idx: end_idx + 1])
        exec_cnt = _count_executable_lines(body_text)
        if exec_cnt >= 1:
            chunks.append({
                "repo": repo,
                "commitSha": commit_sha,
                "filePath": file_path,
                "symbolName": symbol,
                "role": file_role,
                "startLine": start_idx + 1,
                "endLine": end_idx + 1,
                "code": body_text,
                "execLines": exec_cnt,
            })

        i = max(i + 1, end_idx + 1)

    return chunks


def _extract_sliding_window_chunks(repo: str, commit_sha: str, file_path: str, file_role: str, content: str, win: int = 24, step: int = 18) -> List[Dict[str, Any]]:
    """Cửa sổ trượt giữ số dòng gốc dùng cho tệp cấu hình, SQL hoặc tệp không tách được AST."""
    lines = content.splitlines()
    if not lines:
        return []
    chunks: List[Dict[str, Any]] = []
    for start in range(0, min(len(lines), 180), step):
        end = min(len(lines), start + win)
        snippet = "\n".join(lines[start:end])
        if not snippet.strip():
            continue
        chunks.append({
            "repo": repo,
            "commitSha": commit_sha,
            "filePath": file_path,
            "symbolName": file_path.rsplit("/", 1)[-1],
            "role": file_role,
            "startLine": start + 1,
            "endLine": end,
            "code": snippet,
            "execLines": 0 if file_role in ("config_declaration", "import_only") else _count_executable_lines(snippet),
        })
        if end >= len(lines):
            break
    return chunks


def extract_role_aware_chunks(files: Sequence[Dict[str, Any]]) -> Tuple[List[Dict[str, Any]], List[Dict[str, Any]], List[Dict[str, Any]]]:
    """Quét an toàn và phân rã toàn bộ danh sách tệp thành các chunk có nhãn vai trò & số dòng thật."""
    all_chunks: List[Dict[str, Any]] = []
    all_secrets: List[Dict[str, Any]] = []
    all_injections: List[Dict[str, Any]] = []

    for f in files:
        repo = str(f.get("repo") or "").strip()
        sha = str(f.get("commit_sha") or f.get("commitSha") or "").strip()
        path = str(f.get("path") or "").replace("\\", "/").strip()
        raw_content = str(f.get("content") or "")
        if not path or not raw_content.strip():
            continue

        safe_content, secrets, injections = scan_and_sanitize_file(repo, sha, path, raw_content)
        all_secrets.extend(secrets)
        all_injections.extend(injections)

        role = classify_file_role(path)
        ext = ("." + path.lower().rsplit(".", 1)[-1]) if "." in path else ""

        parsed: List[Dict[str, Any]] = []
        if role in ("execution", "test"):
            if ext == ".py":
                parsed = _extract_python_chunks(repo, sha, path, role, safe_content)
            elif ext in (".cs", ".ts", ".tsx", ".js", ".jsx", ".mjs", ".java", ".kt", ".php", ".go", ".dart", ".rs", ".cpp"):
                parsed = _extract_brace_chunks(repo, sha, path, role, safe_content)

        non_import_parsed = [c for c in parsed if c["role"] != "import_only"]
        if not non_import_parsed:
            parsed.extend(_extract_sliding_window_chunks(repo, sha, path, role, safe_content))

        all_chunks.extend(parsed)

    return all_chunks, all_secrets[:12], all_injections[:12]


def normalize_skill_criteria(
    required_skills: Sequence[str],
    optional_skills: Sequence[str],
) -> List[Dict[str, Any]]:
    """
    Chuẩn hóa danh sách kỹ năng thành các nhóm tiêu chí kỹ thuật có hỗ trợ nhánh lựa chọn OR
    (VD: "MySQL hoặc PostgreSQL" / "React | Vue") và loại bỏ hoàn toàn kỹ năng mềm khỏi mẫu số.
    """
    groups: List[Dict[str, Any]] = []
    seen_canonical = set()

    def _add_list(items: Sequence[str], priority: str) -> None:
        for raw in items or []:
            text = str(raw or "").strip()
            if not text:
                continue
            parts = [p.strip() for p in re.split(r"\s+(?:or|hoặc)\s+|\s*[|/]\s*", text, flags=re.IGNORECASE) if p.strip()]
            if text.lower() in ("ci/cd", "c/c++", "qa/qc", "ui/ux", "tcp/ip", "html/css"):
                parts = [text]

            tech_alts: List[str] = []
            for p in parts:
                pl = p.lower().strip()
                if len(pl) < 2 or pl in NON_CODE_SOFT_SKILLS:
                    continue
                if any(soft in pl for soft in ("giao tiếp", "làm việc nhóm", "tiếng anh", "quản lý thời gian", "chủ động")):
                    continue
                tech_alts.append(p)

            if not tech_alts:
                continue

            canonical_key = "|".join(sorted(a.lower() for a in tech_alts))
            if canonical_key in seen_canonical:
                continue
            seen_canonical.add(canonical_key)

            label = " / ".join(tech_alts)
            groups.append({
                "label": label,
                "alternatives": tech_alts,
                "priority": priority,
            })

    _add_list(required_skills, "required")
    _add_list(optional_skills, "optional")
    return groups[:18]


def _build_skill_query_terms(alternatives: Sequence[str]) -> Tuple[List[str], str]:
    """Tạo tập từ khóa kỹ thuật đặc thù cho BM25 và câu truy vấn ngữ nghĩa cho ONNX."""
    terms: List[str] = []
    seen = set()
    for alt in alternatives:
        al = alt.lower().strip()
        for tk in tokenize_code(alt):
            if tk not in seen:
                seen.add(tk)
                terms.append(tk)
        for sig_key, sig_words in SKILL_CODE_SIGNALS.items():
            if al == sig_key or sig_key in al or al in sig_key:
                for sw in sig_words:
                    for tk in tokenize_code(sw):
                        if tk not in seen:
                            seen.add(tk)
                            terms.append(tk)
                    swl = sw.lower().strip()
                    if swl not in seen and len(swl) >= 2:
                        seen.add(swl)
                        terms.append(swl)

    query_text = f"implementation code for {', '.join(alternatives)}: " + " ".join(terms[:18])
    return terms, query_text


def _trim_snippet_around_match(code: str, start_line: int, query_terms: Sequence[str], max_lines: int = 16) -> Tuple[str, int, int]:
    """Cắt gọn đoạn mã tối đa `max_lines` dòng quanh dòng khớp kỹ thuật mạnh nhất, bảo toàn số dòng gốc 100%."""
    lines = code.splitlines()
    if len(lines) <= max_lines:
        return code, start_line, start_line + max(0, len(lines) - 1)

    best_idx = 0
    best_hits = -1
    term_set = [t.lower() for t in query_terms if len(t) >= 2]
    for idx, ln in enumerate(lines):
        ll = ln.lower()
        hits = sum(1 for t in term_set if t in ll)
        if hits > best_hits:
            best_hits = hits
            best_idx = idx

    win_start = max(0, best_idx - 3)
    win_end = min(len(lines), win_start + max_lines)
    if win_end - win_start < max_lines:
        win_start = max(0, win_end - max_lines)

    trimmed = "\n".join(lines[win_start:win_end])
    return trimmed, start_line + win_start, start_line + win_end - 1


def _compute_bm25_scores(doc_tokens_list: List[List[str]], query_terms: List[str], k1: float = 1.5, b: float = 0.75) -> List[float]:
    """Tính điểm BM25 Okapi nhẹ và nhanh trong RAM trên kho chunk mã nguồn."""
    n_docs = len(doc_tokens_list)
    if n_docs == 0 or not query_terms:
        return [0.0] * n_docs

    avg_dl = sum(len(d) for d in doc_tokens_list) / max(1, n_docs)
    unique_q = list(dict.fromkeys(query_terms))

    df: Dict[str, int] = {}
    for q in unique_q:
        df[q] = sum(1 for doc in doc_tokens_list if q in doc)

    scores: List[float] = []
    for doc in doc_tokens_list:
        dl = len(doc)
        if dl == 0:
            scores.append(0.0)
            continue
        tf_map: Dict[str, int] = {}
        for tk in doc:
            tf_map[tk] = tf_map.get(tk, 0) + 1
        s = 0.0
        for q in unique_q:
            tf = tf_map.get(q, 0)
            if tf <= 0:
                continue
            idf = math.log(1.0 + (n_docs - df[q] + 0.5) / (df[q] + 0.5))
            denom = tf + k1 * (1.0 - b + b * (dl / max(1.0, avg_dl)))
            s += idf * (tf * (k1 + 1.0) / max(1e-9, denom))
        scores.append(s)
    return scores


def _has_direct_signal_hit(chunk: Dict[str, Any], alternatives: Sequence[str], query_terms: Sequence[str]) -> Tuple[bool, int]:
    """Kiểm tra có ít nhất 1 tín hiệu khớp từ khóa / API thực thi trong đoạn mã hay tên tệp/hàm không."""
    haystack = f"{chunk['filePath']} {chunk['symbolName']} {chunk['code']}".lower()
    hits = 0
    for alt in alternatives:
        al = alt.lower().strip()
        if len(al) <= 2:
            if re.search(rf"(?<![a-z0-9_]){re.escape(al)}(?![a-z0-9_])", haystack):
                hits += 2
        elif al in haystack:
            hits += 2

    generic_noise = {
        "service", "services", "controller", "model", "models", "app", "data",
        "config", "type", "string", "number", "from", "import", "class",
        "public", "private", "const", "function", "async", "await",
    }
    for t in query_terms:
        if len(t) < 3 or t in generic_noise:
            continue
        if re.search(rf"(?<![a-z0-9_]){re.escape(t)}(?![a-z0-9_])", haystack):
            hits += 1
            if hits >= 5:
                break
    return hits > 0, hits


def analyze_code_evidence(
    files: Sequence[Dict[str, Any]],
    required_skills: Sequence[str],
    optional_skills: Sequence[str] = (),
    embed_model: Any = None,
    mode: str = "hybrid",  # "hybrid" | "vector_only" | "bm25_only"
    exec_threshold: float = 0.42,
) -> Dict[str, Any]:
    """
    Hàm lõi phân tích bằng chứng mã nguồn theo Commit SHA:
    - Trả về bằng chứng 3 mức (`execution_proof` / `config_only` / `missing`) cho từng nhóm tiêu chí.
    - Tính độ phủ kép (`techPresencePct` & `executionCoveragePct` công thức 70/30).
    - Trả danh sách cảnh báo rò rỉ khóa bí mật (đã che mờ), Indirect Prompt Injection,
      bài Live Code Đột biến (`liveCodeChallenges`) và `stylometry`.
    """
    t0 = time.time()
    criteria = normalize_skill_criteria(required_skills, optional_skills)
    chunks, secrets, injections = extract_role_aware_chunks(files)

    doc_tokens_list = [
        tokenize_code(f"{c['filePath']} {c['symbolName']} {c['code'][:1800]}")
        for c in chunks
    ]

    chunk_vecs: Optional[np.ndarray] = None
    if embed_model is not None and mode in ("hybrid", "vector_only") and chunks:
        chunk_texts = [
            f"file: {c['filePath']} | symbol: {c['symbolName']} | role: {c['role']}\n{c['code'][:900]}"
            for c in chunks
        ]
        chunk_vecs = np.asarray(embed_model.encode(chunk_texts, normalize_embeddings=True), dtype=np.float32)

    query_terms_list: List[List[str]] = []
    query_texts: List[str] = []
    for crit in criteria:
        q_terms, q_text = _build_skill_query_terms(crit["alternatives"])
        query_terms_list.append(q_terms)
        query_texts.append(q_text)

    query_vecs: Optional[np.ndarray] = None
    if embed_model is not None and mode in ("hybrid", "vector_only") and query_texts:
        query_vecs = np.asarray(embed_model.encode(query_texts, normalize_embeddings=True), dtype=np.float32)

    skill_results: List[Dict[str, Any]] = []
    top_execution_snippets: List[Dict[str, Any]] = []
    seen_snippet_keys = set()

    for idx, crit in enumerate(criteria):
        alts = crit["alternatives"]
        q_terms = query_terms_list[idx]
        is_test_skill = any(k in crit["label"].lower() for k in ("test", "pytest", "xunit", "jest", "playwright", "selenium", "qa"))
        is_docker_skill = any(k in crit["label"].lower() for k in ("docker", "kubernetes", "ci/cd", "github actions"))

        bm25_raw = _compute_bm25_scores(doc_tokens_list, q_terms) if chunks else []
        exec_bm25_vals = [
            bm25_raw[i] for i, c in enumerate(chunks)
            if c["role"] == "execution" or (c["role"] == "test" and is_test_skill) or (is_docker_skill and c["role"] == "config_declaration")
        ]
        bm25_max_exec = max(exec_bm25_vals) if exec_bm25_vals else 0.0
        bm25_max_cfg = max(bm25_raw) if bm25_raw else 0.0

        dense_scores = [0.0] * len(chunks)
        if chunk_vecs is not None and query_vecs is not None and len(chunks) > 0:
            sims = np.dot(chunk_vecs, query_vecs[idx])
            dense_scores = [float(np.clip(v, 0.0, 1.0)) for v in sims]

        exec_candidates: List[Tuple[float, Dict[str, Any]]] = []
        config_candidates: List[Tuple[float, Dict[str, Any]]] = []

        for c_idx, ch in enumerate(chunks):
            role = ch["role"]
            is_exec_bucket = role == "execution" or (role == "test" and is_test_skill) or (is_docker_skill and role == "config_declaration")
            has_hit, hit_strength = _has_direct_signal_hit(ch, alts, q_terms)
            denom_max = bm25_max_exec if is_exec_bucket else bm25_max_cfg
            bm25_norm = (bm25_raw[c_idx] / max(denom_max, 2.2)) if denom_max > 0 else 0.0
            bm25_scaled = min(1.0, bm25_norm * (0.55 + 0.15 * min(3, hit_strength)))
            dense_s = dense_scores[c_idx]

            if mode == "bm25_only":
                base_score = bm25_scaled
            elif mode == "vector_only":
                base_score = dense_s
            else:
                base_score = (0.45 * bm25_scaled + 0.55 * dense_s) if chunk_vecs is not None else bm25_scaled

            if is_exec_bucket:
                if mode == "hybrid" and not has_hit and dense_s < 0.62:
                    continue
                if mode == "bm25_only" and not has_hit:
                    continue

                role_bonus = 0.10 if (ch["execLines"] >= 3 and has_hit) else (0.04 if is_docker_skill and has_hit else 0.0)
                final_score = round(min(0.99, base_score + role_bonus), 4)
                if final_score >= exec_threshold or (mode == "vector_only" and final_score >= 0.35):
                    exec_candidates.append((final_score, ch))
            else:
                if has_hit and hit_strength >= 2:
                    cfg_score = round(min(0.95, max(base_score, 0.35 + 0.1 * min(4, hit_strength))), 4)
                    config_candidates.append((cfg_score, ch))

        exec_candidates.sort(key=lambda x: (x[0], x[1]["execLines"]), reverse=True)
        config_candidates.sort(key=lambda x: x[0], reverse=True)

        chosen_exec: List[Dict[str, Any]] = []
        used_loc = set()
        for sc, ch in exec_candidates:
            loc = (ch["repo"], ch["filePath"], ch["startLine"])
            if loc in used_loc:
                continue
            used_loc.add(loc)
            snip, s_line, e_line = _trim_snippet_around_match(ch["code"], ch["startLine"], q_terms, max_lines=16)
            item = {
                "repo": ch["repo"],
                "commitSha": ch["commitSha"],
                "commitShaShort": ch["commitSha"][:7] if ch["commitSha"] else "",
                "filePath": ch["filePath"],
                "symbolName": ch["symbolName"],
                "role": ch["role"],
                "startLine": s_line,
                "endLine": e_line,
                "lineRange": f"L{s_line}-L{e_line}",
                "score": sc,
                "snippet": snip,
            }
            chosen_exec.append(item)
            if len(chosen_exec) >= 2:
                break

        chosen_cfg: List[Dict[str, Any]] = []
        if not chosen_exec:
            for sc, ch in config_candidates[:1]:
                snip, s_line, e_line = _trim_snippet_around_match(ch["code"], ch["startLine"], q_terms, max_lines=10)
                chosen_cfg.append({
                    "repo": ch["repo"],
                    "commitSha": ch["commitSha"],
                    "commitShaShort": ch["commitSha"][:7] if ch["commitSha"] else "",
                    "filePath": ch["filePath"],
                    "symbolName": ch["symbolName"],
                    "role": ch["role"],
                    "startLine": s_line,
                    "endLine": e_line,
                    "lineRange": f"L{s_line}-L{e_line}",
                    "score": sc,
                    "snippet": snip,
                })

        if chosen_exec:
            status = "execution_proof"
            evidences = chosen_exec
            summary_note = f"Đã chứng minh bằng mã thực thi tại {chosen_exec[0]['filePath']} ({chosen_exec[0]['lineRange']})."
            best = chosen_exec[0]
            s_key = (best["repo"], best["filePath"], best["startLine"])
            if s_key not in seen_snippet_keys and len(top_execution_snippets) < 6:
                seen_snippet_keys.add(s_key)
                top_execution_snippets.append({**best, "matchedSkill": crit["label"]})
        elif chosen_cfg:
            status = "config_only"
            evidences = chosen_cfg
            summary_note = f"Chỉ mới thấy khai báo/cấu hình tại {chosen_cfg[0]['filePath']} ({chosen_cfg[0]['lineRange']}), chưa thấy hàm xử lý nghiệp vụ."
        else:
            status = "missing"
            evidences = []
            summary_note = "Chưa tìm thấy bằng chứng trong các tệp mã nguồn tiêu biểu đã quét."

        skill_results.append({
            "skill": crit["label"],
            "alternatives": alts,
            "priority": crit["priority"],
            "status": status,
            "note": summary_note,
            "evidences": evidences,
        })

    req_items = [r for r in skill_results if r["priority"] == "required"]
    opt_items = [r for r in skill_results if r["priority"] == "optional"]

    def _ratio(items: List[Dict[str, Any]], statuses: Tuple[str, ...]) -> float:
        if not items:
            return 0.0
        return sum(1 for x in items if x["status"] in statuses) / len(items)

    def _weighted_pct(statuses: Tuple[str, ...]) -> int:
        if req_items and opt_items:
            val = 0.70 * _ratio(req_items, statuses) + 0.30 * _ratio(opt_items, statuses)
        elif req_items:
            val = _ratio(req_items, statuses)
        elif opt_items:
            val = _ratio(opt_items, statuses)
        else:
            val = 0.0
        return int(round(max(0.0, min(1.0, val)) * 100))

    exec_cov_pct = _weighted_pct(("execution_proof",))
    tech_pres_pct = _weighted_pct(("execution_proof", "config_only"))

    if not top_execution_snippets and chunks:
        exec_only = sorted([c for c in chunks if c["role"] == "execution" and c["execLines"] >= 4], key=lambda c: c["execLines"], reverse=True)
        for ch in exec_only[:2]:
            snip, s_line, e_line = _trim_snippet_around_match(ch["code"], ch["startLine"], [], max_lines=16)
            top_execution_snippets.append({
                "repo": ch["repo"],
                "commitSha": ch["commitSha"],
                "commitShaShort": ch["commitSha"][:7] if ch["commitSha"] else "",
                "filePath": ch["filePath"],
                "symbolName": ch["symbolName"],
                "role": ch["role"],
                "startLine": s_line,
                "endLine": e_line,
                "lineRange": f"L{s_line}-L{e_line}",
                "score": 0.50,
                "snippet": snip,
                "matchedSkill": "Mã nghiệp vụ cốt lõi",
            })

    live_code_challenges = generate_live_code_mutations(top_execution_snippets, max_challenges=2)
    stylometry = compute_stylometry_metrics(files, chunks)

    latency_ms = round((time.time() - t0) * 1000.0, 1)
    return {
        "success": True,
        "engine": "AST-RoleAware-Hybrid-BM25-ONNX",
        "latencyMs": latency_ms,
        "filesAnalyzed": len(files),
        "chunksParsed": len(chunks),
        "executionChunksCount": sum(1 for c in chunks if c["role"] == "execution"),
        "configChunksCount": sum(1 for c in chunks if c["role"] in ("config_declaration", "import_only")),
        "criteriaCount": len(skill_results),
        "executionProvenCount": sum(1 for r in skill_results if r["status"] == "execution_proof"),
        "configOnlyCount": sum(1 for r in skill_results if r["status"] == "config_only"),
        "missingCount": sum(1 for r in skill_results if r["status"] == "missing"),
        "techPresencePct": tech_pres_pct,
        "executionCoveragePct": exec_cov_pct,
        "skillEvidences": skill_results,
        "topSnippets": top_execution_snippets,
        "liveCodeChallenges": live_code_challenges,
        "stylometry": stylometry,
        "securityFindings": secrets,
        "promptInjectionFindings": injections,
    }
