# conferir_regras.py [--ref <commit>] [--removidos a,b] [--diff [<ref>]] [--revisadas a,b] — confere o CLAUDE.md e as fichas do JogoIncremental.
#
# Sem dependência externa (só a biblioteca padrão e o git).
# Saída: 0 = tudo certo; 1 = erro (falta nome, glob/índice quebrado, CLAUDE.md grande); 2 = só aviso de ficha a revalidar.
import os
import re
import subprocess
import sys

REF_PADRAO = "HEAD"
LIMITE_CLAUDE_MD = 16 * 1024

EXCECOES = {}

PASTAS_CODIGO = ("Assets/_Game/Scripts/Core/", "Assets/_Game/Scripts/Runtime/", "Assets/_Game/Scripts/Editor/")
ESSENCIA = (
    "Assets/_Game/Scripts/Runtime/Boot/Bootstrap.cs",
)

# Globs de áreas das Ondas 1–4 do JogoIncremental que podem ainda estar em worktrees paralelos antes do merge.
PREFIXOS_ONDAS_PLANEJADAS = (
    "Assets/_Game/Scripts/Core/Camera/",
    "Assets/_Game/Scripts/Core/Grid/",
    "Assets/_Game/Scripts/Core/MiniScenes/",
    "Assets/_Game/Scripts/Core/Production/",
    "Assets/_Game/Scripts/Core/Progression/",
    "Assets/_Game/Scripts/Core/Economy/",
    "Assets/_Game/Scripts/Core/AiTester/",
    "Assets/_Game/Scripts/Runtime/Camera/",
    "Assets/_Game/Scripts/Runtime/Room/",
    "Assets/_Game/Scripts/Runtime/MiniScenes/",
    "Assets/_Game/Scripts/Runtime/Production/",
    "Assets/_Game/Scripts/Runtime/UI/",
    "Assets/_Game/Scripts/Runtime/AiTester/",
    "Assets/_Game/Scripts/Editor/Setup/",
    "Assets/_Game/Resources/Localization/",
    "Assets/_Game/Shaders/",
    "Assets/_Game/UI/",
    "Assets/_Game/Tests/EditMode/",
)

if hasattr(sys.stdout, "reconfigure"):
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")


def git_try(*args, raiz=None):
    r = subprocess.run(["git"] + list(args), cwd=raiz, capture_output=True)
    return r.returncode, r.stdout.decode("utf-8", "replace"), r.stderr.decode("utf-8", "replace")


def git(*args, raiz=None):
    code, out, err = git_try(*args, raiz=raiz)
    if code != 0:
        raise SystemExit("git %s falhou: %s" % (" ".join(args), err.strip()))
    return out


def raiz_repo():
    aqui = os.path.dirname(os.path.abspath(__file__))
    return git("rev-parse", "--show-toplevel", raiz=aqui).strip()


def ler(caminho):
    with open(caminho, encoding="utf-8") as f:
        return f.read()


def sem_cercas(texto):
    return re.sub(r"^```.*?^```[^\n]*$", "", texto, flags=re.S | re.M)


def normal(s):
    return re.sub(r"\s+", " ", s).strip()


def nomes_entre_crases(texto):
    return {normal(m) for m in re.findall(r"`([^`]+)`", sem_cercas(texto)) if normal(m)}


def glob_regex(g):
    i, out = 0, ""
    while i < len(g):
        c = g[i]
        if g.startswith("**/", i):
            out += r"(?:[^/]+/)*"; i += 3; continue
        if g.startswith("**", i):
            out += r".*"; i += 2; continue
        if c == "*":
            out += r"[^/]*"
        elif c == "?":
            out += r"[^/]"
        elif c == "{":
            fim = g.index("}", i)
            out += "(?:" + "|".join(re.escape(x) for x in g[i + 1:fim].split(",")) + ")"
            i = fim
        else:
            out += re.escape(c)
        i += 1
    return re.compile(out + r"\Z")


def frontmatter(texto):
    if not texto.startswith("---\n"):
        return None, "não começa com '---' (frontmatter)"
    fim = texto.find("\n---\n", 3)
    if fim < 0:
        return None, "frontmatter sem o '---' de fechamento"
    linhas = texto[4:fim].split("\n")
    if not linhas or linhas[0].strip() != "paths:":
        return None, "a primeira chave do frontmatter tem de ser 'paths:'"
    globs = []
    for ln in linhas[1:]:
        if not ln.strip():
            continue
        m = re.match(r'^\s+-\s+(?:"([^"]+)"|\'([^\']+)\'|(\S+))\s*$', ln)
        if not m:
            return None, "linha inválida no paths: %r" % ln
        globs.append(m.group(1) or m.group(2) or m.group(3))
    if not globs:
        return None, "paths: vazio"
    return globs, None


def arquivos_git(raiz):
    saida = git("ls-files", "--cached", "--others", "--exclude-standard", raiz=raiz)
    return [l for l in saida.split("\n") if l and not l.endswith(".meta")]


def mudados(raiz, ref):
    target = ref or "HEAD"
    code, saida, _ = git_try("diff", "--name-only", target, raiz=raiz)
    if code != 0:
        saida = ""
    novos = git("ls-files", "--others", "--exclude-standard", raiz=raiz)
    return sorted({l for l in (saida + "\n" + novos).split("\n") if l and not l.endswith(".meta")})


def eh_glob_onda_futura_ausente(raiz, g):
    if not any(g.startswith(p) for p in PREFIXOS_ONDAS_PLANEJADAS):
        return False
    prefixo_fixo = re.split(r"[\*\?\{]", g, maxsplit=1)[0]
    caminho = os.path.join(raiz, prefixo_fixo.replace("/", os.sep))
    if os.path.isfile(caminho):
        return False
    if os.path.isdir(caminho):
        for _, _, fs in os.walk(caminho):
            if any(not f.endswith(".meta") for f in fs):
                return False
    return True


def main(argv):
    ref = REF_PADRAO
    diff_ref = None
    modo_diff = False
    revisadas = set()
    removidos = set()
    i = 0
    while i < len(argv):
        a = argv[i]
        if a == "--ref":
            ref = argv[i + 1]; i += 2; continue
        if a == "--diff":
            modo_diff = True
            if i + 1 < len(argv) and not argv[i + 1].startswith("--"):
                diff_ref = argv[i + 1]; i += 2; continue
            i += 1; continue
        if a == "--removidos":
            removidos = {x.strip().strip("`") for x in argv[i + 1].split(",") if x.strip()}
            i += 2; continue
        if a == "--revisadas":
            revisadas = {x.strip().removesuffix(".md") for x in argv[i + 1].split(",") if x.strip()}
            i += 2; continue
        if a in ("-h", "--help"):
            for ln in ler(__file__).split("\n"):
                if not ln.startswith("#"):
                    break
                print(ln[2:])
            return 0
        raise SystemExit("argumento desconhecido: %s" % a)

    raiz = raiz_repo()
    pasta_regras = os.path.join(raiz, ".claude", "rules")
    claude_md = ler(os.path.join(raiz, "CLAUDE.md"))
    fichas = {}
    if os.path.isdir(pasta_regras):
        for nome in sorted(os.listdir(pasta_regras)):
            if nome.endswith(".md"):
                fichas[nome[:-3]] = ler(os.path.join(pasta_regras, nome))
    erros = []

    # 1. Nada perdido em relação ao commit de referência (se CLAUDE.md já existia nele).
    code_ref, antigo, _ = git_try("show", "%s:CLAUDE.md" % ref, raiz=raiz)
    if code_ref != 0:
        antigo = ""
    else:
        code_ls, tree_out, _ = git_try("ls-tree", "--name-only", ref, ".claude/rules/", raiz=raiz)
        if code_ls == 0:
            for caminho in tree_out.split("\n"):
                if caminho.strip().endswith(".md"):
                    c_show, f_txt, _ = git_try("show", "%s:%s" % (ref, caminho.strip()), raiz=raiz)
                    if c_show == 0:
                        antigo += "\n" + f_txt

    atuais = set()
    for texto in [claude_md] + list(fichas.values()):
        atuais |= nomes_entre_crases(texto)
    faltam = sorted(n for n in nomes_entre_crases(antigo) if n not in atuais and n not in EXCECOES and n not in removidos)
    print("Nomes entre crases do CLAUDE.md + fichas de %s: %d; faltando: %d; exceções: %d; removidos de propósito: %d"
          % (ref, len(nomes_entre_crases(antigo)), len(faltam), len(EXCECOES), len(removidos)))
    for n in faltam:
        erros.append("falta o nome `%s` (estava em %s; tirado de propósito? --removidos)" % (n, ref))

    # 2. Frontmatter e globs.
    todos = arquivos_git(raiz)
    regexes = {}
    for nome, texto in fichas.items():
        globs, erro = frontmatter(texto)
        if erro:
            erros.append(".claude/rules/%s.md: %s" % (nome, erro)); continue
        regexes[nome] = []
        casou_algum_na_ficha = False
        for g in globs:
            rx = glob_regex(g)
            regexes[nome].append((g, rx))
            if any(rx.match(f) for f in todos):
                casou_algum_na_ficha = True
            elif not eh_glob_onda_futura_ausente(raiz, g):
                erros.append(".claude/rules/%s.md: o glob %r não casa com nenhum arquivo do git" % (nome, g))
        if not casou_algum_na_ficha:
            erros.append(".claude/rules/%s.md: nenhum glob casou com arquivos existentes no repositório" % nome)

    # 3. Índice.
    citadas = set(re.findall(r"\.claude/rules/([A-Za-z0-9_\-]+)\.md", claude_md))
    for nome in fichas:
        if nome not in citadas:
            erros.append(".claude/rules/%s.md não está no índice do CLAUDE.md (seção \"Fichas por área\")" % nome)
    for nome in sorted(citadas - set(fichas)):
        erros.append("o CLAUDE.md cita .claude/rules/%s.md, que não existe" % nome)

    # 4. Tamanhos e cobertura.
    tam = len(claude_md.encode("utf-8"))
    print("Tamanhos: CLAUDE.md %d bytes (%.1f KB, limite %d KB)" % (tam, tam / 1024, LIMITE_CLAUDE_MD // 1024))
    if tam > LIMITE_CLAUDE_MD:
        erros.append("CLAUDE.md passou de %d KB: mova fichas de sistema para .claude/rules/" % (LIMITE_CLAUDE_MD // 1024))
    for nome, texto in fichas.items():
        print("  .claude/rules/%s.md %d bytes (%.1f KB), %d globs"
              % (nome, len(texto.encode("utf-8")), len(texto.encode("utf-8")) / 1024, len(regexes.get(nome, []))))
    essencia = [glob_regex(g) for g in ESSENCIA]
    sem_ficha = [f for f in todos if f.startswith(PASTAS_CODIGO) and f.endswith(".cs")
                 and not any(rx.match(f) for rx in essencia)
                 and not any(rx.match(f) for lst in regexes.values() for _g, rx in lst)]
    if sem_ficha:
        print("Aviso: %d arquivo(s) de código sem ficha:" % len(sem_ficha))
        for f in sem_ficha:
            print("  " + f)

    if erros:
        print("\nERRO (%d):" % len(erros))
        for e in erros:
            print("  - " + e)
        return 1
    print("OK: nada perdido, frontmatter e globs válidos, índice completo.")

    if not modo_diff:
        return 0

    alterados = mudados(raiz, diff_ref)
    contra = diff_ref or "HEAD (índice + working tree)"
    print("\nRevalidar fichas (diff contra %s: %d arquivo(s) mudado(s))" % (contra, len(alterados)))
    pendentes, revistas = [], []
    for nome, lst in regexes.items():
        if (".claude/rules/%s.md" % nome) in alterados:
            continue
        casam = [f for f in alterados if not f.startswith(".claude/rules/") and any(rx.match(f) for _g, rx in lst)]
        if not casam:
            continue
        if nome in revisadas:
            revistas.append(nome); continue
        mostra = ", ".join(casam[:6]) + (" … (+%d)" % (len(casam) - 6) if len(casam) > 6 else "")
        pendentes.append(nome)
        print("  revalidar: %s (arquivos: %s)" % (nome, mostra))
    if pendentes:
        print("\n%d ficha(s) a revalidar: abra cada uma, atualize o que mudou ou rode de novo com --revisadas %s"
              % (len(pendentes), ",".join(pendentes)))
        return 2
    if revistas:
        print("Fichas revisadas sem mudança: %s" % ", ".join(sorted(revistas)))
    else:
        print("Nenhuma ficha a revalidar.")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
