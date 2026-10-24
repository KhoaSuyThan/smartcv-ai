@echo off
cd AiMatchService

if not exist venv (
    echo [Khoi tao] Dang tao moi truong ao Python venv...
    python -m venv venv
)

call venv\Scripts\activate

REM Chi chay pip install o lan dau tien khi chua co installed.lock
if not exist venv\installed.lock (
    echo [Cai dat lan dau] Dang cai dat thu vien requirements.txt - chi chay 1 lan duy nhat...
    pip install -r requirements.txt
    if errorlevel 1 (
        echo [Loi] Cai dat thu vien requirements that bai! Khong tao installed.lock de lan sau thu lai.
        pause
        exit /b 1
    )
    echo da_cai_dat > venv\installed.lock
)

echo [San sang] Dang khoi chay Server AI...
python main.py
pause
