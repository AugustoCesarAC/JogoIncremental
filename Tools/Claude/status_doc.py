#!/usr/bin/env python3
"""status_doc.py — põe/troca o status no NOME dos docs (número + tipo na frente) e corrige todas as referências.

Uso: python Tools/Claude/status_doc.py <doc> <STATUS> [<doc> <STATUS> ...]
     STATUS = PERGUNTA | PENDENTE | ANDAMENTO | FINALIZADO (ou o número 0–3)
"""
import os
import re
import subprocess
import sys

if hasattr(sys.stdout, "reconfigure"):
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")

STATUS = ("PERGUNTA", "PENDENTE", "ANDAMENTO", "FINALIZADO")
OLD_PREFIX = ("PERGUNTAS_PENDENTES", "ANDAMENTO", "PENDENTE", "FINALIZADO")
OLD_SUFFIX = ("FINALIZADO", "EM_ANDAMENTO", "PENDENTES")
TEXT = (".md", ".cs", ".shader", ".hlsl", ".py", ".sh", ".txt", ".json", ".uxml", ".uss", ".csv", ".yml", ".yaml", ".asmdef")


def base_of(name):
    name = os.path.splitext(os.path.basename(name))[0]
    m = re.match(r"^[0-3]_(PERGUNTA|PENDENTE|ANDAMENTO|FINALIZADO)_(.+)$", name)
    if m:
        return m.group(2)
    for s in OLD_PREFIX:
        if name.startswith(s + "_"):
            return name[len(s) + 1:]
    for s in OLD_SUFFIX:
        if name.endswith("_" + s):
            return name[: -len(s) - 1]
    return name


def find_doc(arg):
    files = subprocess.run(["git", "ls-files", "--cached", "--others", "--exclude-standard", "Docs"], capture_output=True, text=True, check=True).stdout.split()
    want = base_of(arg)
    hits = [f for f in files if f.endswith(".md") and base_of(f) == want]
    if len(hits) != 1:
        sys.exit(f"[status] '{arg}': achei {len(hits)} docs ({hits})")
    return hits[0]


def fix_references(renames):
    if not renames:
        return
    pattern = re.compile(r"(?<![\w-])(" + "|".join(re.escape(k) for k in sorted(renames, key=len, reverse=True)) + r")")
    targets = subprocess.run(["git", "ls-files", "--cached", "--others", "--exclude-standard"], capture_output=True, text=True, check=True).stdout.split("\n")
    mem = os.environ.get("MEMORIA")
    if mem and os.path.isdir(mem):
        targets += [os.path.join(mem, f) for f in os.listdir(mem) if f.endswith(".md")]
    changed = 0
    for path in targets:
        if not path or not path.endswith(TEXT) or not os.path.isfile(path):
            continue
        try:
            with open(path, encoding="utf-8", newline="") as f:
                text = f.read()
        except (UnicodeDecodeError, OSError):
            continue
        new_text = pattern.sub(lambda m: renames[m.group(1)], text)
        if new_text != text:
            with open(path, "w", encoding="utf-8", newline="") as f:
                f.write(new_text)
            changed += 1
    print(f"[status] {len(renames)} doc(s) renomeado(s), {changed} arquivo(s) com referência corrigida")


def main(argv):
    if len(argv) < 2 or len(argv) % 2:
        sys.exit(__doc__)
    plan = []
    for doc, status in zip(argv[0::2], argv[1::2]):
        status = status.upper()
        if status.isdigit() and int(status) < len(STATUS):
            status = STATUS[int(status)]
        if status not in STATUS:
            sys.exit(f"[status] status inválido: {status} (use {', '.join(STATUS)} ou 0–3)")
        old = find_doc(doc)
        new = os.path.join(os.path.dirname(old), f"{STATUS.index(status)}_{status}_{base_of(old)}.md").replace("\\", "/")
        if old != new:
            plan.append((old, new))
    tracked = set(subprocess.run(["git", "ls-files", "Docs"], capture_output=True, text=True, check=True).stdout.split())
    renames = {}
    for old, new in plan:
        if old in tracked:
            subprocess.run(["git", "mv", old, new], check=True)
        else:
            os.rename(old, new)
        renames[os.path.basename(old)] = os.path.basename(new)
        print(f"[status] {old} -> {new}")
    fix_references(renames)


if __name__ == "__main__":
    main(sys.argv[1:])
