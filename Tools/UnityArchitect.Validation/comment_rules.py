#!/usr/bin/env python3
"""Find the C# comments rule B4 of AGENTS.md does not allow: outside a method, a comment belongs only to an interface,
an abstract class or a class with virtual members; inside a method, a comment is one line."""

from __future__ import annotations

import re
from dataclasses import dataclass

SCANNER = re.compile(r'(?P<comment>//[^\n]*|/\*.*?\*/)'
                     r'|(?P<text>\$*"{3,}.*?"{3,}|(?:\$@|@\$|@)"(?:[^"]|"")*"|\$?"(?:\\.|[^"\\\n])*"'
                     r"|'(?:\\.|[^'\\\n])+')", re.DOTALL)
DIRECTIVE = re.compile(r'^[ \t]*#[^\n]*', re.MULTILINE)
TYPE = re.compile(r'\b(class|struct|record|interface|enum)\s+(?:struct\s+|class\s+)?([A-Za-z_]\w*)')
CONTRACT_MEMBER = re.compile(r'\b(?:virtual|abstract)\b')


@dataclass(frozen=True)
class Comment:
    start: int
    end: int
    first_line: int
    last_line: int
    trailing: bool


@dataclass
class Scope:
    kind: str
    name: str = ''
    contract: bool = False


def blank(text: str) -> str:
    return re.sub(r'[^\n]', ' ', text)


def split_source(source: str) -> tuple[str, list[Comment]]:
    comments: list[Comment] = []

    def replace(match: re.Match) -> str:
        if match.group('comment') is not None:
            line_start = source.rfind('\n', 0, match.start()) + 1
            first = source.count('\n', 0, match.start())
            comments.append(Comment(match.start(), match.end(), first, first + match.group().count('\n'),
                                    bool(source[line_start:match.start()].strip())))
        return blank(match.group())

    code = SCANNER.sub(replace, source)
    return DIRECTIVE.sub(lambda match: blank(match.group()), code), comments


def blocks(comments: list[Comment]) -> list[list[Comment]]:
    grouped: list[list[Comment]] = []
    for comment in comments:
        previous = grouped[-1][-1] if grouped else None
        if previous and not comment.trailing and not previous.trailing and \
                comment.first_line == previous.last_line + 1:
            grouped[-1].append(comment)
        else:
            grouped.append([comment])
    return grouped


def scope_of(header: str, parent: Scope | None, known_contracts: frozenset[str]) -> Scope:
    if parent is not None and parent.kind == 'member':
        return Scope('member')
    if re.search(r'\bnamespace\b', header):
        return Scope('namespace')
    match = TYPE.search(re.sub(r'\bwhere\b.*', '', header, flags=re.DOTALL))
    if match and '=' not in header[:match.start()].split(']')[-1]:
        contract = match.group(1) == 'interface' or bool(re.search(r'\babstract\b', header[:match.start()]))
        return Scope('type', match.group(2), contract or match.group(2) in known_contracts)
    return Scope('member') if parent is not None and parent.kind == 'type' else Scope('namespace')


def events(code: str) -> list[tuple[int, str, str]]:
    found, start = [], 0
    for match in re.finditer(r'[{};]', code):
        found.append((match.start(), match.group(), code[start:match.start()]))
        start = match.end()
    return found


def contract_names(source: str) -> set[str]:
    """Types of this file that are contracts; a partial class is one when any of its files says so."""
    code, _ = split_source(source)
    names: set[str] = set()
    stack: list[Scope] = []
    for _, mark, header in events(code):
        if stack and stack[-1].kind == 'type' and mark in '{;' and CONTRACT_MEMBER.search(header) \
                and not TYPE.search(header):
            names.add(stack[-1].name)
        if mark == '{':
            stack.append(scope_of(header, stack[-1] if stack else None, frozenset()))
            if stack[-1].kind == 'type' and stack[-1].contract:
                names.add(stack[-1].name)
        elif mark == '}' and stack:
            stack.pop()
    return names


def precedes_contract(code: str, position: int, known_contracts: frozenset[str]) -> bool:
    header = re.split(r'[{};]', code[position:], maxsplit=1)[0]
    scope = scope_of(header, Scope('namespace'), known_contracts)
    return scope.kind == 'type' and scope.contract


def expression_body(code: str, position: int) -> bool:
    return '=>' in re.split(r'[{};]', code[:position])[-1]


def wrong_comments(source: str, known_contracts: frozenset[str] = frozenset()) -> list[Comment]:
    code, comments = split_source(source)
    known = known_contracts | contract_names(source)
    marks, index, stack, wrong = events(code), 0, [], []
    for block in blocks(comments):
        while index < len(marks) and marks[index][0] < block[0].start:
            _, mark, header = marks[index]
            if mark == '{':
                stack.append(scope_of(header, stack[-1] if stack else None, known))
            elif mark == '}' and stack:
                stack.pop()
            index += 1
        scope = stack[-1] if stack else None
        if scope is not None and scope.kind == 'member' or expression_body(code, block[0].start):
            allowed = block[0].first_line == block[-1].last_line
        elif scope is not None and scope.kind == 'type' and scope.contract:
            allowed = True
        else:
            allowed = not block[0].trailing and precedes_contract(code, block[-1].end, known)
        if not allowed:
            wrong.extend(block)
    return wrong
