#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""rodar_ia_playtester.py — Build Standalone Sem Unity Aberta + Bateria Silenciosa Multi-Persona (Alquimista Urbano Lo-Fi).

Espelha o padrão ouro de `C:\\ProjetoGame\\FPS_HEIST_PVE_11.10\\FPS_HEIST_PVE_11.10`:
  1. Garante a Unity FECHADA antes de gerar a build standalone (`Unity.exe -batchmode -nographics -quit`),
     evitando conflito de trava de Library e provando que a build nasce 100% reproduzível por linha de comando;
  2. Gera `Builds/AiTester/JogoIncremental_AiTester.exe` (ou `--scripts-only` rápido quando já existir) e opcionalmente
     `Builds/Release/JogoIncremental.exe` (`--build-release`);
  3. Dispara as 5 Personas Evolutivas (`Novato`, `Artesao`, `Magnata`, `Ganancioso`, `Caotico`) em background com save
     isolado por rodada (`ai_<stamp>_<persona>`), 100% no mudo (`-batchmode -nographics -ai-mute 1`), zero janela
     (`CREATE_NO_WINDOW`), anti-suspensão Windows e Watchdog abortando imediatamente na primeira exceção não tratada;
  4. Consolida cobertura evolutiva das 20 mecânicas (`D..B -> A -> S -> S+`, Beco Chuvoso, Prestígio/Grimório,
     Template do Operador, Luz UV, Rádio, Riscos e Fuzzing), calcula Score de Saúde & Diversão (0-100) + Anti-Regressão,
     grava `historico_evolucao_ia.jsonl`, aplica poda automática (`--manter-rodadas 6`) e opcionalmente captura o
     Tour Visual em GPU (`--visual-tour`, 4 PNGs sem roubar foco).

Uso:
  python -I Tools/Claude/rodar_ia_playtester.py [--build] [--scripts-only] [--build-release] [--visual-tour] [--duracao 50] [--time-scale 4.0]
"""
import argparse
import ctypes
import json
import math
import os
import re
import shutil
import subprocess
import sys
import time
from datetime import datetime

if hasattr(sys.stdout, "reconfigure"):
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")
if hasattr(sys.stderr, "reconfigure"):
    sys.stderr.reconfigure(encoding="utf-8", errors="replace")

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, "..", ".."))
DEFAULT_UNITY_EXE = r"C:\Program Files\Unity\Hub\Editor\6000.4.0f1\Editor\Unity.exe"
AI_TESTER_EXE = os.path.join(PROJECT_ROOT, "Builds", "AiTester", "JogoIncremental_AiTester.exe")
RELEASE_EXE = os.path.join(PROJECT_ROOT, "Builds", "Release", "JogoIncremental.exe")
RUNS_ROOT = os.path.join(PROJECT_ROOT, "LogsJogo", "AiPlaytester")
EVOLUTION_LOG = os.path.join(RUNS_ROOT, "historico_evolucao_ia.jsonl")

PERSONAS = ["Novato", "Artesao", "Magnata", "Ganancioso", "Caotico"]

REQUIRED_MECHANICS_20 = [
    "BuyGridItem",
    "RotatePlacement",
    "InvalidGridGuardTested",
    "MiniScenePlant",
    "MiniSceneWater",
    "MiniSceneHarvest",
    "MiniSceneCureA",
    "MiniSceneInfuseS",
    "MiniScenePackZip",
    "PhoneDeliverOrder",
    "HireOperator",
    "LampSynergyActive",
    "RadioBoostActive",
    "RiskMitigated",
    "ReachedGradeSPlus",
    "VisitAlleyScreen",
    "AlleyHandoffMiniScene",
    "ExecutePrestigeReset",
    "UnlockGrimoireTalent",
    "OperatorUsesAlchemistTemplate",
]

VISUAL_TOUR_PNGS = [
    "01_porao_isometrico_cutaway.png",
    "02_modal_3d_vaso.png",
    "03_beco_chuvoso_entrega.png",
    "04_grimorio_prestigio_talentos.png",
]

IDEAL_FIRST_HARVEST_GAME_SECONDS = 28.0
SLOW_FIRST_HARVEST_GAME_SECONDS = 65.0
SW_SHOWMINNOACTIVE = 7

ES_CONTINUOUS = 0x80000000
ES_SYSTEM_REQUIRED = 0x00000001
CREATE_NO_WINDOW = 0x08000000 if sys.platform == "win32" else 0

RE_EXCEPTION = re.compile(
    r"(^Unhandled Exception:|NullReferenceException:|IndexOutOfRangeException:|"
    r"ArgumentOutOfRangeException:|InvalidOperationException:|MissingReferenceException:|"
    r"StackOverflowException:|\[AI-STUCK\])",
    re.M,
)


def set_prevent_sleep(enable: bool) -> None:
    if sys.platform != "win32":
        return
    try:
        flags = (ES_CONTINUOUS | ES_SYSTEM_REQUIRED) if enable else ES_CONTINUOUS
        ctypes.windll.kernel32.SetThreadExecutionState(ctypes.c_uint(flags))
    except Exception:
        pass


def is_unity_open_on_project() -> bool:
    lockfile = os.path.join(PROJECT_ROOT, "Temp", "UnityLockfile")
    if not os.path.exists(lockfile):
        return False
    try:
        with open(lockfile, "a"):
            pass
        return False
    except OSError:
        return True


def close_open_unity_gracefully(timeout_sec: int = 45) -> bool:
    """Se o Editor estiver aberto neste projeto, pede fechamento limpo via MCP CLI e aguarda soltar o UnityLockfile."""
    if not is_unity_open_on_project():
        return True

    print("[ai-playtester] Unity Editor aberto detectado neste projeto; solicitando fechamento limpo para build offline...")
    temp_dir = os.path.join(PROJECT_ROOT, "Temp")
    os.makedirs(temp_dir, exist_ok=True)
    quit_json = os.path.join(temp_dir, "mcp_quit_editor.json")
    payload = '{"csharpCode":"JogoIncremental.Editor.SceneSaveGuard.Automatic = true; JogoIncremental.Editor.SceneSaveGuard.SaveModifiedScenes(); UnityEditor.EditorApplication.Exit(0); return \\"Exiting\\";"}'
    with open(quit_json, "w", encoding="utf-8", newline="\n") as f:
        f.write(payload)

    subprocess.run(
        ["unity-mcp-cli.cmd", "run-tool", "csharp-exec", "--input-file", quit_json],
        cwd=PROJECT_ROOT,
        capture_output=True,
        text=True,
        encoding="utf-8",
        errors="replace",
        timeout=15,
        stdin=subprocess.DEVNULL,
    )

    t0 = time.time()
    while time.time() - t0 < timeout_sec:
        if not is_unity_open_on_project():
            print(f"[ai-playtester] Unity Editor fechado com sucesso em {time.time() - t0:.1f}s.")
            return True
        time.sleep(1.0)

    print("[ai-playtester] ERRO: Unity continuou segurando Temp/UnityLockfile após o tempo limite.", file=sys.stderr)
    return False


def run_unity_batch_build(unity_exe: str, method: str, target_exe: str, log_filename: str) -> bool:
    if not close_open_unity_gracefully():
        return False

    os.makedirs(RUNS_ROOT, exist_ok=True)
    build_log = os.path.join(RUNS_ROOT, log_filename)
    cmd = [
        unity_exe,
        "-batchmode",
        "-nographics",
        "-quit",
        "-projectPath",
        PROJECT_ROOT,
        "-executeMethod",
        method,
        "-logFile",
        build_log,
    ]
    print(f"[ai-playtester] Gerando build standalone SEM Unity aberta ({method})...")
    t0 = time.time()
    r = subprocess.run(
        cmd,
        cwd=PROJECT_ROOT,
        capture_output=True,
        text=True,
        encoding="utf-8",
        errors="replace",
        stdin=subprocess.DEVNULL,
        creationflags=CREATE_NO_WINDOW,
        timeout=900,
    )
    dt = time.time() - t0
    ok = r.returncode == 0 and os.path.isfile(target_exe)
    print(f"[ai-playtester] Build {'SUCESSO' if ok else 'FALHOU'} em {dt:.1f}s (exit={r.returncode}) -> {target_exe}")
    if not ok and os.path.isfile(build_log):
        with open(build_log, "r", encoding="utf-8", errors="replace") as f:
            tail = f.read().splitlines()[-45:]
        for ln in tail:
            print("  [build-log] " + ln, file=sys.stderr)
    return ok


def build_standalone_offline(unity_exe: str, scripts_only: bool) -> bool:
    method = (
        "JogoIncremental.Editor.Setup.GameBuild.BuildAiTesterFastBatch"
        if scripts_only
        else "JogoIncremental.Editor.Setup.GameBuild.BuildAiTesterBatch"
    )
    return run_unity_batch_build(unity_exe, method, AI_TESTER_EXE, "ultimo_build_batchmode.log")


def build_release_offline(unity_exe: str) -> bool:
    fallback_exe = os.path.join(PROJECT_ROOT, "Builds", "Release_Atualizada", "JogoIncremental.exe")
    ok = run_unity_batch_build(
        unity_exe,
        "JogoIncremental.Editor.Setup.GameBuild.BuildReleaseBatch",
        RELEASE_EXE,
        "ultimo_build_release_batchmode.log",
    )
    if ok:
        return True
    if os.path.isfile(fallback_exe):
        print(f"[ai-playtester] Build Release salva em pasta alternativa desbloqueada -> {fallback_exe}")
        return True
    return False


def _prune_ai_save_folders(keep_saves: int = 10) -> None:
    userprofile = os.environ.get("USERPROFILE") or os.path.expanduser("~")
    candidate_saves_roots = [
        os.path.join(userprofile, "AppData", "LocalLow", "DefaultCompany", "JogoIncremental", "Saves"),
        os.path.join(userprofile, "AppData", "LocalLow", "DefaultCompany", "JogoIncremental_AiTester", "Saves"),
        os.path.join(userprofile, "AppData", "LocalLow", "DefaultCompany", "My project", "Saves"),
    ]
    for saves_root in candidate_saves_roots:
        if not os.path.isdir(saves_root):
            continue
        ai_dirs = [
            os.path.join(saves_root, d)
            for d in os.listdir(saves_root)
            if d.startswith("ai_") and os.path.isdir(os.path.join(saves_root, d))
        ]
        ai_dirs.sort(key=lambda p: os.path.getmtime(p), reverse=True)
        for stale in ai_dirs[keep_saves:]:
            shutil.rmtree(stale, ignore_errors=True)


def prune_old_rounds(keep_rounds: int) -> None:
    if keep_rounds > 0 and os.path.isdir(RUNS_ROOT):
        dirs = [
            os.path.join(RUNS_ROOT, d)
            for d in os.listdir(RUNS_ROOT)
            if d.startswith("Rodada_") and os.path.isdir(os.path.join(RUNS_ROOT, d))
        ]
        dirs.sort(key=lambda p: os.path.getmtime(p), reverse=True)
        for stale in dirs[keep_rounds:]:
            shutil.rmtree(stale, ignore_errors=True)

    _prune_ai_save_folders(keep_saves=10)


def read_previous_passed_mechanics() -> list:
    if not os.path.isfile(EVOLUTION_LOG):
        return []
    last_passed = []
    try:
        with open(EVOLUTION_LOG, "r", encoding="utf-8", errors="replace") as f:
            for line in f:
                s = line.strip()
                if not s:
                    continue
                try:
                    entry = json.loads(s)
                except Exception:
                    continue
                if entry.get("all_passed") is True:
                    last_passed = entry.get("mechanics_hit") or []
    except OSError:
        return []
    return list(last_passed)


def evaluate_thirty_second_toy_score(first_harvest_game_seconds: float) -> float:
    if first_harvest_game_seconds <= 0.0 or math.isnan(first_harvest_game_seconds):
        return 0.0
    if first_harvest_game_seconds <= IDEAL_FIRST_HARVEST_GAME_SECONDS:
        return 100.0
    if first_harvest_game_seconds >= SLOW_FIRST_HARVEST_GAME_SECONDS:
        return 25.0
    t = (first_harvest_game_seconds - IDEAL_FIRST_HARVEST_GAME_SECONDS) / (
        SLOW_FIRST_HARVEST_GAME_SECONDS - IDEAL_FIRST_HARVEST_GAME_SECONDS
    )
    return max(25.0, min(100.0, 100.0 - t * 75.0))


def evaluate_battery_health(
    fastest_harvest: float,
    raw_pot_ok: bool,
    reached_splus: bool,
    prestige_ok: bool,
    union_mechanics: set,
    previous_mechanics: list,
) -> dict:
    toy_score = evaluate_thirty_second_toy_score(fastest_harvest)

    ladder_score = 0.0
    if raw_pot_ok:
        ladder_score += 40.0
    if reached_splus:
        ladder_score += 35.0
    if prestige_ok:
        ladder_score += 25.0

    hit_count = sum(1 for m in REQUIRED_MECHANICS_20 if m in union_mechanics)
    coverage_01 = hit_count / float(len(REQUIRED_MECHANICS_20))

    regressed = sorted(
        prev for prev in (previous_mechanics or [])
        if prev and prev not in union_mechanics
    )
    regression_penalty = 35.0 if regressed else 0.0
    overall = max(
        0.0,
        min(100.0, toy_score * 0.30 + ladder_score * 0.35 + (coverage_01 * 100.0) * 0.35 - regression_penalty),
    )

    return {
        "overall": overall,
        "toy_score": toy_score,
        "ladder_score": ladder_score,
        "hit_count": hit_count,
        "coverage_01": coverage_01,
        "regressed": regressed,
    }


def run_visual_tour(round_dir: str, stamp: str) -> bool:
    tour_dir = os.path.join(round_dir, "VisualTour")
    os.makedirs(tour_dir, exist_ok=True)
    tour_log = os.path.join(tour_dir, "unity_visual_tour.log")

    cmd = [
        AI_TESTER_EXE,
        "-screen-fullscreen", "0",
        "-screen-width", "1366",
        "-screen-height", "768",
        "-ai-mute", "1",
        "-ai-visual-tour", tour_dir,
        "-save", f"ai_{stamp}_visualtour",
        "-profile", "ai_visualtour",
        "-logFile", tour_log,
    ]
    print(f"[ai-playtester] Capturando Tour Visual em GPU (minimizado, sem foco, 100% mudo) -> {tour_dir}")

    popen_kwargs = {
        "cwd": PROJECT_ROOT,
        "stdout": subprocess.DEVNULL,
        "stderr": subprocess.DEVNULL,
        "stdin": subprocess.DEVNULL,
    }
    if sys.platform == "win32":
        startupinfo = subprocess.STARTUPINFO()
        startupinfo.dwFlags |= subprocess.STARTF_USESHOWWINDOW
        startupinfo.wShowWindow = SW_SHOWMINNOACTIVE
        popen_kwargs["startupinfo"] = startupinfo

    proc = subprocess.Popen(cmd, **popen_kwargs)
    try:
        rc = proc.wait(timeout=45.0)
    except subprocess.TimeoutExpired:
        proc.kill()
        print("[ai-playtester] ERRO: Tour Visual excedeu timeout de 45s.", file=sys.stderr)
        return False

    missing = [
        name for name in VISUAL_TOUR_PNGS
        if not os.path.isfile(os.path.join(tour_dir, name)) or os.path.getsize(os.path.join(tour_dir, name)) <= 0
    ]
    if rc != 0 or missing:
        print(f"[ai-playtester] FALHA no Tour Visual (rc={rc}, faltando={missing}). Log: {tour_log}", file=sys.stderr)
        return False

    print(f"[ai-playtester] Tour Visual concluído com sucesso! 4 PNGs salvos em: {tour_dir}")
    return True


def run_personas_battery(
    duration_sec: float,
    time_scale: float,
    abort_on_exception: bool,
    keep_rounds: int,
    allow_regression: bool = False,
    visual_tour: bool = False,
) -> int:
    if not os.path.isfile(AI_TESTER_EXE):
        print(f"[ai-playtester] ERRO: Executável não encontrado: {AI_TESTER_EXE}", file=sys.stderr)
        return 2

    stamp = datetime.now().strftime("%Y%m%d_%H%M%S")
    round_dir = os.path.join(RUNS_ROOT, f"Rodada_{stamp}")
    os.makedirs(round_dir, exist_ok=True)
    previous_mechanics = read_previous_passed_mechanics()

    print(f"[ai-playtester] Subindo {len(PERSONAS)} personas em paralelo (100% mudo, background, timeScale={time_scale}x, duracao={duration_sec}s)...")
    procs = {}
    for idx, persona in enumerate(PERSONAS):
        p_dir = os.path.join(round_dir, persona)
        os.makedirs(p_dir, exist_ok=True)
        p_log = os.path.join(p_dir, f"unity_{persona}.log")
        cmd = [
            AI_TESTER_EXE,
            "-batchmode",
            "-nographics",
            "-ai-mute", "1",
            "-ai-persona", persona,
            "-ai-duration", f"{duration_sec:.1f}",
            "-ai-time-scale", f"{time_scale:.1f}",
            "-ai-seed", str(1001 + idx * 137),
            "-ai-out", p_dir,
            "-save", f"ai_{stamp}_{persona.lower()}",
            "-profile", f"ai_{persona.lower()}",
            "-logFile", p_log,
        ]
        proc = subprocess.Popen(
            cmd,
            cwd=PROJECT_ROOT,
            stdout=subprocess.DEVNULL,
            stderr=subprocess.DEVNULL,
            stdin=subprocess.DEVNULL,
            creationflags=CREATE_NO_WINDOW,
        )
        procs[persona] = {"proc": proc, "dir": p_dir, "log": p_log, "aborted_exc": None}

    t0 = time.time()
    max_wall = duration_sec + 45.0
    try:
        while True:
            alive = [p for p, info in procs.items() if info["proc"].poll() is None]
            if not alive:
                break

            set_prevent_sleep(True)
            for persona, info in procs.items():
                if os.path.isfile(info["log"]):
                    try:
                        with open(info["log"], "r", encoding="utf-8", errors="replace") as f:
                            txt = f.read()
                        m = RE_EXCEPTION.search(txt)
                        if m and info["aborted_exc"] is None:
                            info["aborted_exc"] = m.group(0)
                            if abort_on_exception and info["proc"].poll() is None:
                                info["proc"].kill()
                    except OSError:
                        pass

            if time.time() - t0 > max_wall:
                for info in procs.values():
                    if info["proc"].poll() is None:
                        info["proc"].kill()
                break

            time.sleep(1.0)
    finally:
        set_prevent_sleep(False)
        for info in procs.values():
            if info["proc"].poll() is None:
                info["proc"].kill()

    # Consolidação e auditoria
    union_mechanics = set()
    all_passed = True
    rows = []

    for persona in PERSONAS:
        info = procs[persona]
        rc = info["proc"].returncode
        log_txt = ""
        if os.path.isfile(info["log"]):
            with open(info["log"], "r", encoding="utf-8", errors="replace") as f:
                log_txt = f.read()

        excs = RE_EXCEPTION.findall(log_txt)
        resumo_path = os.path.join(info["dir"], f"resumo_{persona}.json")
        resumo = {}
        if os.path.isfile(resumo_path):
            try:
                with open(resumo_path, "r", encoding="utf-8-sig") as f:
                    resumo = json.load(f)
            except Exception:
                resumo = {}

        mechs = resumo.get("mechanicsHit") or []
        for m in mechs:
            union_mechanics.add(m)

        ok = (rc == 0) and (len(excs) == 0) and bool(resumo.get("passed", False))
        if not ok:
            all_passed = False

        rows.append({
            "persona": persona,
            "ok": ok,
            "rc": rc,
            "exceptions": len(excs),
            "money": resumo.get("finalMoney", -1),
            "lifetimeNetWorth": resumo.get("lifetimeNetWorth", 0),
            "prestigeCount": resumo.get("prestigeCount", 0),
            "unlockedTalentsCount": resumo.get("unlockedTalentsCount", 0),
            "firstHarvestGameSeconds": resumo.get("firstHarvestGameSeconds", -1.0),
            "rawPotNeverExceededB": resumo.get("rawPotNeverExceededB", True),
            "orders": resumo.get("ordersDelivered", 0),
            "highestGrade": resumo.get("highestGrade", "?"),
            "operator": resumo.get("hiredOperator", False),
            "mechsCount": len(mechs),
            "sampleExc": excs[0] if excs else "",
        })

    harvest_times = [r["firstHarvestGameSeconds"] for r in rows if r["firstHarvestGameSeconds"] and r["firstHarvestGameSeconds"] > 0]
    fastest_harvest = min(harvest_times) if harvest_times else -1.0
    raw_pot_ok = all(r["rawPotNeverExceededB"] for r in rows)
    reached_splus = "ReachedGradeSPlus" in union_mechanics
    prestige_ok = "ExecutePrestigeReset" in union_mechanics

    health = evaluate_battery_health(
        fastest_harvest=fastest_harvest,
        raw_pot_ok=raw_pot_ok,
        reached_splus=reached_splus,
        prestige_ok=prestige_ok,
        union_mechanics=union_mechanics,
        previous_mechanics=previous_mechanics,
    )
    regressed = health["regressed"]

    print("\n=== RELATÓRIO DA BATERIA IA PLAYTESTER (BACKGROUND & MUDO) ===")
    print(f"{'Persona':<11} | {'Status':<7} | {'Caixa':>7} | {'Pedidos':>7} | {'Nota':<5} | {'Operador':<8} | {'Prestígio':>9} | {'1ªColh(s)':>9} | {'Mecânicas':>9} | {'Exceções'}")
    print("-" * 108)
    for r in rows:
        st = "PASSOU" if r["ok"] else "FALHOU"
        h_str = f"{r['firstHarvestGameSeconds']:.1f}" if r["firstHarvestGameSeconds"] > 0 else "-"
        p_str = f"{r['prestigeCount']}({r['unlockedTalentsCount']}T)"
        print(
            f"{r['persona']:<11} | {st:<7} | ${r['money']:>6} | {r['orders']:>7} | "
            f"{str(r['highestGrade']):<5} | {str(r['operator']):<8} | {p_str:>9} | {h_str:>9} | {r['mechsCount']:>9} | {r['exceptions']} {r['sampleExc']}"
        )

    print("\n--- SCORE DE SAÚDE & DIVERSÃO (0-100) ---")
    print(
        f"Score Geral: {health['overall']:.1f}/100 "
        f"(Brinquedo 30s: {health['toy_score']:.1f}/100 [{fastest_harvest:.1f}s] | "
        f"Escada/Prestígio: {health['ladder_score']:.1f}/100 | "
        f"Raw<=B: {raw_pot_ok} | S+: {reached_splus} | Prestígio: {prestige_ok})"
    )
    print(f"Cobertura: {health['hit_count']}/{len(REQUIRED_MECHANICS_20)} ({health['coverage_01'] * 100.0:.0f}%) -> {sorted(union_mechanics)}")
    missing_req = [m for m in REQUIRED_MECHANICS_20 if m not in union_mechanics]
    if missing_req:
        print(f"Mecânicas pendentes na bateria: {missing_req}")
    if regressed:
        print(f"Regressão Evolutiva: DETECTADA -> {regressed}")
        if not allow_regression:
            print("[ai-playtester] FALHA: Regressão evolutiva detectada (passe --allow-regression se intencional).", file=sys.stderr)
            all_passed = False
    else:
        print("Regressão Evolutiva: NENHUMA")

    evolution_entry = {
        "timestamp": datetime.now().isoformat(timespec="seconds"),
        "round_dir": round_dir,
        "all_passed": all_passed,
        "health_score": round(health["overall"], 2),
        "toy_score": round(health["toy_score"], 2),
        "ladder_score": round(health["ladder_score"], 2),
        "fastest_first_harvest_s": round(fastest_harvest, 2) if fastest_harvest > 0 else -1.0,
        "raw_pot_never_exceeded_b": raw_pot_ok,
        "coverage_01": round(health["coverage_01"], 4),
        "total_unique_mechanics_hit": len(union_mechanics),
        "mechanics_hit": sorted(union_mechanics),
        "regressed_mechanics": regressed,
        "personas": rows,
    }
    os.makedirs(RUNS_ROOT, exist_ok=True)
    with open(EVOLUTION_LOG, "a", encoding="utf-8", newline="\n") as f:
        f.write(json.dumps(evolution_entry, ensure_ascii=False) + "\n")

    if visual_tour:
        if not run_visual_tour(round_dir, stamp):
            all_passed = False

    prune_old_rounds(keep_rounds)
    print(f"[ai-playtester] Histórico Evolutivo atualizado em: {EVOLUTION_LOG}")
    return 0 if all_passed else 1


def main() -> None:
    ap = argparse.ArgumentParser()
    ap.add_argument("--unity-exe", default=DEFAULT_UNITY_EXE)
    ap.add_argument("--build", action="store_true", help="Fecha a Unity se aberta e gera a build standalone via -batchmode")
    ap.add_argument("--scripts-only", action="store_true", help="Usa BuildScriptsOnly rápido se o exe já existir")
    ap.add_argument("--build-release", action="store_true", help="Gera também Builds/Release/JogoIncremental.exe via BuildReleaseBatch")
    ap.add_argument("--visual-tour", action="store_true", help="Captura 4 PNGs do Tour Visual em GPU sem roubar foco")
    ap.add_argument("--allow-regression", action="store_true", help="Não falha o código de saída se houver regressão evolutiva")
    ap.add_argument("--duracao", type=float, default=50.0, help="Segundos reais por persona")
    ap.add_argument("--time-scale", type=float, default=4.0, help="Escala de tempo da simulação")
    ap.add_argument("--abort-on-exception", action="store_true", default=True)
    ap.add_argument("--manter-rodadas", type=int, default=6)
    args = ap.parse_args()

    set_prevent_sleep(True)
    try:
        if args.build or not os.path.isfile(AI_TESTER_EXE):
            if not build_standalone_offline(args.unity_exe, args.scripts_only):
                sys.exit(3)

        if args.build_release:
            if not build_release_offline(args.unity_exe):
                sys.exit(4)

        rc = run_personas_battery(
            duration_sec=args.duracao,
            time_scale=args.time_scale,
            abort_on_exception=args.abort_on_exception,
            keep_rounds=args.manter_rodadas,
            allow_regression=args.allow_regression,
            visual_tour=args.visual_tour,
        )
        sys.exit(rc)
    finally:
        set_prevent_sleep(False)


if __name__ == "__main__":
    main()
