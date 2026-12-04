"""testes_core.py — roda os testes EditMode das regras puras (Game.Core) do JogoIncremental SEM a Unity (dotnet test incremental).

Uso (de qualquer pasta do repositório ou de um worktree):
  python -I Tools/Claude/testes_core.py [filtro] [--lista] [--integracao] [--limpo]
  filtro       = trecho do nome do teste/classe (vira --filter "FullyQualifiedName~filtro" do dotnet test)
  --lista      = mostra também quais arquivos de teste ficaram só para a Unity
  --integracao = só compila e imprime "Classe<TAB>nº de testes" das classes que NÃO rodam aqui
  --limpo      = limpa o cache incremental deste worktree antes de compilar/testar
"""
import hashlib
import json
import os
import re
import shutil
import subprocess
import sys
import tempfile
import time
from xml.sax.saxutils import quoteattr

if hasattr(sys.stdout, "reconfigure"):
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")
if hasattr(sys.stderr, "reconfigure"):
    sys.stderr.reconfigure(encoding="utf-8", errors="replace")

CORE = os.path.join("Assets", "_Game", "Scripts", "Core")
TESTES = os.path.join("Assets", "_Game", "Tests", "EditMode")
ERRO = re.compile(r"^\s*(.+?\.cs)\((\d+),(\d+)\): error (\w+): (.*?)(?: \[[^\]]*\])?$")
PACOTES = [("NUnit", "3.14.0"), ("NUnit3TestAdapter", "4.6.0"), ("Microsoft.NET.Test.Sdk", "17.12.0")]


def detectar_tfm():
    """Detecta o maior SDK .NET instalado (net10.0, net9.0 ou net8.0), com fallback para net10.0."""
    try:
        r = subprocess.run(["dotnet", "--list-sdks"], capture_output=True, text=True, encoding="utf-8", timeout=5)
        majors = []
        for ln in r.stdout.splitlines():
            m = re.match(r"^\s*(\d+)\.", ln)
            if m:
                majors.append(int(m.group(1)))
        for preferido in (10, 9, 8):
            if preferido in majors:
                return f"net{preferido}.0"
        if majors:
            return f"net{max(majors)}.0"
    except (OSError, subprocess.SubprocessError):
        pass
    return "net10.0"


def regex_fora_do_core(core_dir):
    """Reconhece AssaltoManager (e outros jogos _BaseEstudio) para separar testes de Runtime/Editor dos testes puros."""
    namespaces = {"JogoIncremental", "AssaltoManager", "LoudMoney", "CombatVeicular"}
    asmdef = os.path.join(core_dir, "Game.Core.asmdef")
    if os.path.isfile(asmdef):
        try:
            with open(asmdef, encoding="utf-8-sig") as f:
                ns = (json.load(f).get("rootNamespace") or "").strip()
            if ns:
                raiz = ns.split(".")[0]
                if raiz and raiz != "Core":
                    namespaces.add(raiz)
        except (OSError, ValueError):
            pass
    alt = "|".join(rf"{re.escape(n)}\.(?!Core\b)" for n in sorted(namespaces))
    return re.compile(rf"^\s*using\s+(static\s+)?(UnityEngine|UnityEditor|Unity\.|{alt})", re.M)


def git(root, *args):
    return subprocess.run(["git", "-C", root, *args], capture_output=True, text=True, encoding="utf-8").stdout.strip()


def raizes():
    aqui = os.path.dirname(os.path.abspath(__file__))
    root = git(aqui, "rev-parse", "--show-toplevel") or os.path.abspath(os.path.join(aqui, "..", ".."))
    comum = git(root, "rev-parse", "--path-format=absolute", "--git-common-dir")
    return os.path.normpath(root), os.path.normpath(os.path.dirname(comum) if comum else root)


def abrir_pasta_build(root, limpo):
    chave = hashlib.sha1(os.path.normcase(root).encode("utf-8")).hexdigest()[:12]
    cache = os.path.join(tempfile.gettempdir(), f"testes-core-cache-{chave}")
    os.makedirs(cache, exist_ok=True)
    trava = os.path.join(cache, ".lock")
    try:
        fd = os.open(trava, os.O_CREAT | os.O_EXCL | os.O_WRONLY)
        os.write(fd, str(os.getpid()).encode("ascii"))
        os.close(fd)
    except OSError:
        return tempfile.mkdtemp(prefix="testes-core-"), None, True

    if limpo:
        for nome in os.listdir(cache):
            if nome == ".lock":
                continue
            alvo = os.path.join(cache, nome)
            if os.path.isdir(alvo):
                shutil.rmtree(alvo, ignore_errors=True)
            else:
                try:
                    os.remove(alvo)
                except OSError:
                    pass
    return cache, trava, False


def fechar_pasta_build(pasta, trava, apagar_pasta):
    if trava:
        try:
            os.remove(trava)
        except OSError:
            pass
    if apagar_pasta:
        shutil.rmtree(pasta, ignore_errors=True)


def assinatura_arquivo(caminho):
    try:
        st = os.stat(caminho)
        return [st.st_mtime_ns, st.st_size]
    except OSError:
        return None


def carregar_excluidos_cache(pasta_cache):
    arq = os.path.join(pasta_cache, "excluidos_unity.json")
    try:
        with open(arq, encoding="utf-8") as f:
            dados = json.load(f)
            return dados if isinstance(dados, dict) else {}
    except (OSError, ValueError):
        return {}


def salvar_excluidos_cache(pasta_cache, mapa):
    arq = os.path.join(pasta_cache, "excluidos_unity.json")
    try:
        with open(arq, "w", encoding="utf-8") as f:
            json.dump(mapa, f)
    except OSError:
        pass


def gravar_se_mudou(caminho, texto):
    if os.path.exists(caminho):
        try:
            with open(caminho, encoding="utf-8") as f:
                if f.read() == texto:
                    return
        except OSError:
            pass
    with open(caminho, "w", encoding="utf-8") as f:
        f.write(texto)


def pasta(root, main, rel):
    return os.path.join(root if os.path.isdir(os.path.join(root, rel)) else main, rel)


def cs_de(d):
    if not os.path.isdir(d):
        return []
    return sorted(os.path.join(a, f) for a, _, fs in os.walk(d) for f in fs if f.endswith(".cs"))


def csproj(arquivos, tfm):
    itens = "\n".join(f"    <Compile Include={quoteattr(a)} />" for a in arquivos)
    pacotes = "\n".join(f'    <PackageReference Include="{n}" Version="{v}" />' for n, v in PACOTES)
    return f"""<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>{tfm}</TargetFramework>
    <LangVersion>9.0</LangVersion>
    <EnableDefaultItems>false</EnableDefaultItems>
    <ImplicitUsings>disable</ImplicitUsings>
    <Nullable>disable</Nullable>
    <IsPackable>false</IsPackable>
    <IsTestProject>true</IsTestProject>
    <AssemblyName>JogoIncremental.TestesCore</AssemblyName>
    <NoWarn>CS0162;CS0168;CS0219;CS0414;CS0649;CS8632;NUnit2005;NUnit2006</NoWarn>
  </PropertyGroup>
  <ItemGroup>
{itens}
  </ItemGroup>
  <ItemGroup>
{pacotes}
  </ItemGroup>
</Project>
"""


def separar(core, testes, unity, proj, pasta_cache, tfm):
    excluidos_cache = carregar_excluidos_cache(pasta_cache)
    mudou_cache = False
    ainda_testes = []
    for t in testes:
        chave = os.path.normcase(os.path.normpath(t))
        sig = assinatura_arquivo(t)
        if sig is not None and excluidos_cache.get(chave) == sig:
            unity.append(t)
        else:
            ainda_testes.append(t)
    testes[:] = ainda_testes

    assets_json = os.path.join(pasta_cache, "obj", "project.assets.json")
    for _ in range(8):
        gravar_se_mudou(proj, csproj(core + testes, tfm))
        cmd = ["dotnet", "build", proj, "-nologo", "-v", "q", "-clp:NoSummary"]
        if os.path.exists(assets_json):
            cmd.append("--no-restore")
        r = subprocess.run(cmd, capture_output=True, text=True, encoding="utf-8", errors="replace", stdin=subprocess.DEVNULL)
        if r.returncode != 0 and "--no-restore" in cmd and ("NETSDK1004" in r.stdout or "project.assets.json" in r.stdout):
            r = subprocess.run(cmd[:-1], capture_output=True, text=True, encoding="utf-8", errors="replace", stdin=subprocess.DEVNULL)
        ruins = {os.path.normcase(os.path.normpath(m.group(1)))
                 for m in map(ERRO.match, r.stdout.splitlines()) if m}
        if r.returncode == 0:
            if mudou_cache:
                salvar_excluidos_cache(pasta_cache, excluidos_cache)
            return
        no_core = [l for l in r.stdout.splitlines() if ERRO.match(l) and os.path.normcase(CORE) in os.path.normcase(l)]
        saem = [t for t in testes if os.path.normcase(t) in ruins]
        if no_core or not saem:
            print("[testes-core] FALHOU: não compila", file=sys.stderr)
            for l in sorted(set(no_core or [l for l in r.stdout.splitlines() if " error " in l]))[:40]:
                print("  " + l.strip(), file=sys.stderr)
            sys.exit(1)
        for t in saem:
            testes.remove(t)
            unity.append(t)
            sig = assinatura_arquivo(t)
            if sig is not None:
                excluidos_cache[os.path.normcase(os.path.normpath(t))] = sig
                mudou_cache = True
    print("[testes-core] FALHOU: ainda não compila depois de 8 rodadas tirando testes", file=sys.stderr)
    sys.exit(1)


LIMPA = re.compile(r"""//[^\n]*|/\*.*?\*/|@"(?:[^"]|"")*"|\$?"(?:[^"\\\n]|\\.)*"|'(?:[^'\\\n]|\\.)+'""", re.S)
TOKEN = re.compile(r"\bclass\s+(\w+)|\[\s*(?:NUnit\.Framework\.)?(Test|TestCase|UnityTest|TestCaseSource)\b|[{};]")


def classes_com_teste(texto):
    texto = LIMPA.sub(lambda m: " " * len(m.group(0)) if m.group(0).startswith(("//", "/*")) else '""', texto)
    pilha, pendente, prof, contas = [], None, 0, {}
    for m in TOKEN.finditer(texto):
        t = m.group(0)
        if m.group(1):
            pendente = m.group(1)
        elif m.group(2):
            if pilha:
                contas[pilha[-1][0]] = contas.get(pilha[-1][0], 0) + 1
        elif t == "{":
            prof += 1
            if pendente:
                pilha.append((pendente, prof))
                pendente = None
        elif t == "}":
            if pilha and pilha[-1][1] == prof:
                pilha.pop()
            prof -= 1
        elif t == ";":
            pendente = None
    return contas


def integracao(unity):
    contas = {}
    for f in unity:
        with open(f, encoding="utf-8-sig") as h:
            for c, n in classes_com_teste(h.read()).items():
                contas[c] = contas.get(c, 0) + n
    for c in sorted(contas):
        print(f"{c}\t{contas[c]}")
    print(f"[testes-core] integração: {len(contas)} classe(s), ~{sum(contas.values())} teste(s) pelo código, "
          f"em {len(unity)} arquivo(s) fora do dotnet", file=sys.stderr)


def main():
    args = sys.argv[1:]
    lista = "--lista" in args
    so_integracao = "--integracao" in args
    limpo = "--limpo" in args
    filtro = next((a for a in args if not a.startswith("--")), None)
    root, main_root = raizes()
    pasta_core = pasta(root, main_root, CORE)
    fora = regex_fora_do_core(pasta_core)
    core = cs_de(pasta_core)
    testes, unity = [], []
    for f in cs_de(pasta(root, main_root, TESTES)):
        with open(f, encoding="utf-8-sig") as h:
            (unity if fora.search(h.read()) else testes).append(f)

    tfm = detectar_tfm()
    tmp, trava, apagar_pasta = abrir_pasta_build(root, limpo)
    proj = os.path.join(tmp, "TestesCore.csproj")
    t0 = time.time()
    try:
        separar(core, testes, unity, proj, tmp, tfm)
        if so_integracao:
            integracao(unity)
            sys.exit(0)

        cmd = ["dotnet", "test", proj, "--no-build", "--no-restore", "-nologo", "-v", "q", "--logger", "console;verbosity=minimal"]
        if filtro:
            cmd += ["--filter", f"FullyQualifiedName~{filtro}"]
        r = subprocess.run(cmd, cwd=root, capture_output=True, text=True, encoding="utf-8", errors="replace", stdin=subprocess.DEVNULL)
        linhas = [l.rstrip() for l in r.stdout.splitlines() if l.strip()]
        resumo = [l for l in linhas if re.search(r"(Aprovado|Passed|Com falha|Failed|Ignorado|Skipped|Total)\s*[:!-]", l)]
        falhas = [l for l in linhas if not l.lstrip().startswith(("Build", "Determinando", "Determining", "Restaur", "Teste", "Test run", "Uma total", "A total", "Starting", "Iniciando"))]
        ok = r.returncode == 0
        print(f"[testes-core] {'PASSOU' if ok else 'FALHOU'} em {time.time() - t0:.1f} s ({tfm}) — {len(testes)} arquivo(s) de teste aqui, "
              f"{len(unity)} só na Unity")
        for l in (resumo[-3:] if ok else falhas[:80]):
            print("  " + l.strip())
        if lista:
            print("  só na Unity: " + ", ".join(os.path.basename(u) for u in sorted(unity)))
        sys.exit(0 if ok else 1)
    finally:
        fechar_pasta_build(tmp, trava, apagar_pasta)


if __name__ == "__main__":
    main()
