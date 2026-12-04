#!/usr/bin/env python3
"""trava.py — Trava cross-platform (Windows/PowerShell + POSIX) do Editor da Unity, compatível com trava.sh.

Uso:
  python -I Tools/Claude/trava.py pegar <dono> [espera_max_s]
  python -I Tools/Claude/trava.py soltar <dono>
  python -I Tools/Claude/trava.py ver
"""
import os
import shutil
import subprocess
import sys
import time

if hasattr(sys.stdout, "reconfigure"):
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")

ABANDONO_SEGUNDOS = 2700  # 45 min
ESPERA_PADRAO_SEGUNDOS = 1200  # 20 min


def caminho_trava():
    aqui = os.path.dirname(os.path.abspath(__file__))
    try:
        r = subprocess.run(
            ["git", "-C", aqui, "rev-parse", "--path-format=absolute", "--git-common-dir"],
            capture_output=True, text=True, encoding="utf-8"
        )
        comum = r.stdout.strip()
        raiz_principal = os.path.dirname(comum) if (r.returncode == 0 and comum) else os.path.abspath(os.path.join(aqui, "..", ".."))
    except OSError:
        raiz_principal = os.path.abspath(os.path.join(aqui, "..", ".."))
    probes = os.path.join(raiz_principal, "Tools", "Claude", "probes")
    os.makedirs(probes, exist_ok=True)
    return os.path.join(probes, ".trava-unity")


def ler_dono(lock_dir):
    arq = os.path.join(lock_dir, "dono")
    try:
        with open(arq, encoding="utf-8") as f:
            return f.read().strip()
    except OSError:
        return ""


def idade_segundos(lock_dir):
    arq = os.path.join(lock_dir, "dono")
    try:
        return max(0, int(time.time() - os.path.getmtime(arq)))
    except OSError:
        try:
            return max(0, int(time.time() - os.path.getmtime(lock_dir)))
        except OSError:
            return 0


def gravar_dono(lock_dir, quem):
    arq = os.path.join(lock_dir, "dono")
    with open(arq, "w", encoding="utf-8", newline="\n") as f:
        f.write(quem + "\n")


def main(argv):
    if not argv:
        print("uso: trava.py pegar <dono> [espera_s] | soltar <dono> | ver")
        return 2

    acao = argv[0].lower()
    lock_dir = caminho_trava()

    if acao == "ver":
        if os.path.isdir(lock_dir):
            print(f"[trava] com {ler_dono(lock_dir) or '?'} há {idade_segundos(lock_dir)} s")
        else:
            print("[trava] livre")
        return 0

    if acao == "pegar":
        if len(argv) < 2 or not argv[1].strip():
            print("uso: trava.py pegar <dono> [espera_s]")
            return 2
        quem = argv[1].strip()
        espera = int(argv[2]) if len(argv) >= 3 else ESPERA_PADRAO_SEGUNDOS
        limite = time.time() + max(0, espera)
        while True:
            criou = False
            try:
                os.mkdir(lock_dir)
                criou = True
            except FileExistsError:
                pass

            atual = ler_dono(lock_dir)
            if criou or atual == quem:
                gravar_dono(lock_dir, quem)
                print(f"[trava] com {quem}")
                return 0

            if idade_segundos(lock_dir) > ABANDONO_SEGUNDOS:
                print(f"[trava] abandonada por {atual}; tomando")
                shutil.rmtree(lock_dir, ignore_errors=True)
                continue

            if time.time() >= limite:
                print(f"[trava] ocupada por {atual} (desisti)")
                return 1
            time.sleep(2.0)

    if acao == "soltar":
        if len(argv) < 2 or not argv[1].strip():
            print("uso: trava.py soltar <dono>")
            return 2
        quem = argv[1].strip()
        atual = ler_dono(lock_dir)
        if os.path.isdir(lock_dir) and atual == quem:
            shutil.rmtree(lock_dir, ignore_errors=True)
            print("[trava] solta")
            return 0
        print(f"[trava] não era de {quem} ({atual or 'livre'})")
        return 0

    print("uso: trava.py pegar <dono> [espera_s] | soltar <dono> | ver")
    return 2


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
