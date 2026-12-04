"""checar.py — compila o jogo AssaltoManager SEM a Unity (dotnet build incremental), em ~2–5 s e sem a trava.

Uso (de qualquer pasta do repositório ou de um worktree):
  python -I Tools/Claude/checar.py [core|runtime|editor|testes] [--avisos] [--limpo]
  sem argumento = tudo (Core → Runtime → Editor → Testes); com um, compila até ele.
  --avisos      = mostra também os avisos dos arquivos mexidos (git diff + novos).
  --limpo       = limpa o cache incremental deste worktree antes de compilar.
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
import xml.etree.ElementTree as ET

PROJETOS = ["Game.Core", "Game.Runtime", "Game.Editor", "Game.Tests.EditMode"]
ATALHOS = {"core": 0, "runtime": 1, "editor": 2, "testes": 3}
ASMDEF_DIRS = {
    "Game.Core": os.path.join("Assets", "_Game", "Scripts", "Core"),
    "Game.Runtime": os.path.join("Assets", "_Game", "Scripts", "Runtime"),
    "Game.Editor": os.path.join("Assets", "_Game", "Scripts", "Editor"),
    "Game.Tests.EditMode": os.path.join("Assets", "_Game", "Tests", "EditMode"),
}
SAIDA = "utf-8"
if hasattr(sys.stdout, "reconfigure"):
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")


def git(root, *args):
    return subprocess.run(["git", "-C", root, *args], capture_output=True, text=True, encoding="utf-8").stdout.strip()


def raizes():
    aqui = os.path.dirname(os.path.abspath(__file__))
    root = git(aqui, "rev-parse", "--show-toplevel")
    if not root:
        root = os.path.abspath(os.path.join(aqui, "..", ".."))
    comum = git(root, "rev-parse", "--path-format=absolute", "--git-common-dir")
    main = os.path.dirname(comum) if comum else root
    return os.path.normpath(root), os.path.normpath(main)


def abrir_pasta_build(root, limpo):
    chave = hashlib.sha1(os.path.normcase(root).encode("utf-8")).hexdigest()[:12]
    cache = os.path.join(tempfile.gettempdir(), f"checar-cache-{chave}")
    os.makedirs(cache, exist_ok=True)
    trava = os.path.join(cache, ".lock")
    try:
        fd = os.open(trava, os.O_CREAT | os.O_EXCL | os.O_WRONLY)
        os.write(fd, str(os.getpid()).encode("ascii"))
        os.close(fd)
    except OSError:
        return tempfile.mkdtemp(prefix="checar-"), None, True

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


def pasta_do_asmdef(nome, itens):
    pastas = [os.path.dirname(i.replace("\\", "/")) for i in itens if i]
    if pastas:
        return os.path.commonpath(pastas)
    return ASMDEF_DIRS.get(nome)


def arquivos_cs(base, rel):
    raiz = os.path.join(base, rel)
    saida = []
    if not os.path.isdir(raiz):
        return saida
    for d, subdirs, files in os.walk(raiz):
        if d != raiz and any(f.endswith(".asmdef") for f in files):
            subdirs[:] = []
            continue
        saida += [os.path.join(d, f) for f in files if f.endswith(".cs")]
    return sorted(saida)


def gerar(nome, root, main, tmp):
    origem = os.path.join(main, nome + ".csproj")
    usando_fallback = False
    if not os.path.exists(origem):
        fallback_nome = "Assembly-CSharp-Editor.csproj" if nome in ("Game.Editor", "Game.Tests.EditMode") else "Assembly-CSharp.csproj"
        fallback = os.path.join(main, fallback_nome)
        if not os.path.exists(fallback):
            sys.exit(f"[checar] falta {origem}: aguarde o operador-unity atualizar os .csproj na Unity.")
        origem = fallback
        usando_fallback = True
    arvore = ET.parse(origem)
    proj = arvore.getroot()
    obj = os.path.join(tmp, "obj", nome) + os.sep
    out = os.path.join(tmp, "out") + os.sep
    fonte = None

    for pg in proj.iter("PropertyGroup"):
        for el in pg:
            if el.tag in ("BaseIntermediateOutputPath", "IntermediateOutputPath"):
                el.text = obj
            elif el.tag == "OutputPath":
                el.text = out
            elif el.tag == "BaseDirectory":
                el.text = main
            elif el.tag == "AssemblyName":
                el.text = nome

    trocou_compilados = False
    for grupo in list(proj.iter("ItemGroup")):
        compilados = [el for el in grupo if el.tag == "Compile"]
        if compilados:
            rel = ASMDEF_DIRS[nome] if usando_fallback else pasta_do_asmdef(nome, [el.get("Include") for el in compilados])
            for el in list(grupo):
                if el.tag in ("Compile", "None"):
                    grupo.remove(el)
            base = root if os.path.isdir(os.path.join(root, rel)) else main
            fonte = (rel, base)
            for cs in arquivos_cs(base, rel):
                ET.SubElement(grupo, "Compile", Include=cs)
            trocou_compilados = True
        for el in list(grupo):
            if el.tag == "ProjectReference":
                ref = os.path.splitext(os.path.basename(el.get("Include")))[0]
                grupo.remove(el)
                if not usando_fallback:
                    r = ET.SubElement(grupo, "Reference", Include=ref)
                    ET.SubElement(r, "HintPath").text = os.path.join(out, ref + ".dll")
            elif el.tag in ("Analyzer", "Reference"):
                inc = el.get("Include") or ""
                if usando_fallback and nome == "Game.Core" and ("Unity" in inc or inc.startswith("Assembly-CSharp")):
                    grupo.remove(el)
                    continue
                if el.tag == "Analyzer" and not os.path.isabs(inc):
                    el.set("Include", os.path.join(main, inc))
                hp = el.find("HintPath")
                if hp is not None and hp.text and not os.path.isabs(hp.text):
                    hp.text = os.path.join(main, hp.text)

    if usando_fallback:
        grupo_refs = ET.SubElement(proj, "ItemGroup")
        deps = {
            "Game.Runtime": ["Game.Core"],
            "Game.Editor": ["Game.Core", "Game.Runtime"],
            "Game.Tests.EditMode": ["Game.Core", "Game.Runtime", "Game.Editor"],
        }.get(nome, [])
        for dep in deps:
            r = ET.SubElement(grupo_refs, "Reference", Include=dep)
            ET.SubElement(r, "HintPath").text = os.path.join(out, dep + ".dll")

    if not trocou_compilados and nome in ASMDEF_DIRS:
        rel = ASMDEF_DIRS[nome]
        base = root if os.path.isdir(os.path.join(root, rel)) else main
        fonte = (rel, base)
        grupo = ET.SubElement(proj, "ItemGroup")
        for cs in arquivos_cs(base, rel):
            ET.SubElement(grupo, "Compile", Include=cs)

    if fonte is not None:
        aplicar_asmdef(proj, nome, os.path.join(fonte[1], fonte[0]), main)

    destino = os.path.join(tmp, nome + ".csproj")
    xml_texto = ET.tostring(proj, encoding="unicode")
    gravar_se_mudou(destino, xml_texto)
    return destino, fonte


def pacotes_instalados(main):
    try:
        with open(os.path.join(main, "Packages", "manifest.json"), encoding="utf-8") as f:
            return json.load(f).get("dependencies", {})
    except (OSError, ValueError):
        return {}


def aplicar_asmdef(proj, nome, pasta, main):
    asmdef = os.path.join(pasta, nome + ".asmdef")
    if not os.path.exists(asmdef):
        return
    try:
        with open(asmdef, encoding="utf-8") as f:
            dados = json.load(f)
    except (OSError, ValueError):
        return
    existentes = {el.get("Include") for el in proj.iter("Reference")}
    grupo = next(proj.iter("ItemGroup"), None)
    for ref in dados.get("references", []):
        if ref in existentes or ref.startswith("GUID:"):
            continue
        dll = os.path.join(main, "Library", "ScriptAssemblies", ref + ".dll")
        if os.path.exists(dll) and grupo is not None:
            r = ET.SubElement(grupo, "Reference", Include=ref)
            ET.SubElement(r, "HintPath").text = dll
            print(f"[checar] {nome}: referência {ref} pela DLL de Library/ScriptAssemblies (asmdef mexido)")
    instalados = pacotes_instalados(main)
    novos = [vd["define"] for vd in dados.get("versionDefines", []) if vd.get("name") in instalados and vd.get("define")]
    if not novos:
        return
    for pg in proj.iter("PropertyGroup"):
        dc = pg.find("DefineConstants")
        if dc is not None:
            atuais = set((dc.text or "").split(";"))
            faltam = [d for d in novos if d not in atuais]
            if faltam:
                dc.text = ";".join([dc.text or ""] + faltam).strip(";")
                print(f"[checar] {nome}: define(s) {', '.join(faltam)} (versionDefines do asmdef)")
            return


def mexidos(root):
    nomes = git(root, "diff", "--name-only", "HEAD").splitlines()
    nomes += git(root, "ls-files", "--others", "--exclude-standard").splitlines()
    return {os.path.normcase(os.path.normpath(os.path.join(root, n))) for n in nomes if n.endswith(".cs")}


def main():
    args = [a.lower() for a in sys.argv[1:]]
    avisos = "--avisos" in args
    limpo = "--limpo" in args
    alvo = next((ATALHOS[a] for a in args if a in ATALHOS), len(PROJETOS) - 1)
    root, main_root = raizes()
    tmp, trava, apagar_pasta = abrir_pasta_build(root, limpo)
    meus = mexidos(root) if avisos else set()
    linha = re.compile(r"^\s*(.+?\.cs)\((\d+),(\d+)\): (error|warning) (\w+): (.*?)(?: \[[^\]]*\])?$")
    falhou = False
    t0 = time.time()
    try:
        for nome in PROJETOS[: alvo + 1]:
            csproj, fonte = gerar(nome, root, main_root, tmp)
            assets_json = os.path.join(tmp, "obj", nome, "project.assets.json")
            cmd = ["dotnet", "build", csproj, "-nologo", "-v", "q", "-clp:NoSummary"]
            if os.path.exists(assets_json):
                cmd.append("--no-restore")
            r = subprocess.run(cmd, capture_output=True, text=True, encoding=SAIDA, errors="replace")
            if r.returncode != 0 and "--no-restore" in cmd and "project.assets.json" in r.stdout:
                r = subprocess.run(cmd[:-1], capture_output=True, text=True, encoding=SAIDA, errors="replace")
            erros, avs = [], []
            for l in r.stdout.splitlines():
                m = linha.match(l)
                if not m:
                    continue
                arq = os.path.normpath(m.group(1))
                rel = os.path.relpath(arq, root) if os.path.normcase(arq).startswith(os.path.normcase(root)) else arq
                texto = f"  {rel}:{m.group(2)} {m.group(5)} {m.group(6)}"
                if m.group(4) == "error":
                    erros.append(texto)
                elif os.path.normcase(arq) in meus:
                    avs.append(texto)
            erros, avs = sorted(set(erros)), sorted(set(avs))
            de = "" if fonte is None or fonte[1] == root else " (pasta da cópia principal)"
            if r.returncode != 0 and not erros:
                erros = ["  " + l for l in r.stdout.splitlines() if "error" in l.lower()][:20] or ["  (dotnet falhou sem erro de C#)"]
            print(f"[checar] {nome}: {'FALHOU, ' + str(len(erros)) + ' erro(s)' if erros else 'ok'}{de}")
            for e in erros[:60]:
                print(e)
            for a in avs[:40]:
                print("  aviso:" + a[1:])
            if erros:
                falhou = True
                break
    finally:
        fechar_pasta_build(tmp, trava, apagar_pasta)
    print(f"[checar] {'FALHOU' if falhou else 'PASSOU'} em {time.time() - t0:.1f} s ({root})")
    sys.exit(1 if falhou else 0)


if __name__ == "__main__":
    main()
