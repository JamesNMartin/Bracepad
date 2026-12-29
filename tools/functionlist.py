"""Writes src/Caret/Data/functionList/*.xml: the rules that find classes and functions.

Usage: python tools/functionlist.py

The rules were written for Bracepad from the syntax of each language. The file format is the one Notepad++ uses, so people can
add rules of their own. Every expression ignores case unless it starts with (?-i), "." also fits line breaks, and "^" and "$"
fit at every line."""
import shutil
from pathlib import Path
from xml.sax.saxutils import quoteattr

folder = Path(__file__).resolve().parent.parent/'src/Caret/Data/functionList'
# Building blocks. PAREN is a parameter list, with brackets inside brackets.
S = r'[ \t]*'; CC = r'/\*.*?\*/|//[^\n]*'; STR = r'"(?:\\.|[^"\\\n])*"|' + r"'(?:\\.|[^'\\\n])*'"
def nest(o, c, n=3):
    r = f'[^{o}{c}]*'
    for _ in range(n): r = f'(?:[^{o}{c}]|{o}{r}{c})*'
    return o + r + c
PAREN = r'\((?:[^()"\']++|' + STR + r'|\((?:[^()"\']++|' + STR + r'|\((?:[^()]++|\([^()]*\))*+\)|["\'])*+\)|["\'])*+\)'; LINE = r'(?:^|(?<=[{};]))[ \t]*'; ANGLE = nest('<', '>'); BRACK = nest(r'\[', r'\]')
C_NOT = r'(?!(?:if|for|foreach|while|switch|catch|return|else|new|throw|using|lock|fixed|sizeof|delete|do|case|goto|await|yield|synchronized|when|and|or|not|in|is|as|typeof|function|assert|defined)\b)'

def last_word(ch=r'\w'): return rf'[{ch}]+(?=\s*\()'
def lang(comment=None, function=None, name=None, owner=None, header=None, header_name=None, marks=(r'\{', r'\}'), member=None, member_name=None): return locals()

# C, C++ and what looks like them: a name, brackets and a body.
c_function = rf'(?-i){LINE}(?!(?:else|return|typedef|new|delete|throw|case|goto|#)\b)(?:template\s*{ANGLE}\s*)?(?:[A-Za-z_][\w:]*(?:{ANGLE})?(?:::[\w:]+)?[\s*&]+)*{C_NOT}(?:[A-Za-z_~][\w]*(?:{ANGLE})?::)*(?:~?[A-Za-z_]\w*|operator\s*(?:\(\)|[^\s(]+|[\w ]+))\s*{PAREN}\s*(?:const|noexcept(?:{PAREN})?|override|final|volatile|&&?|->\s*[\w:<>*& ,]+|\s)*(?::\s*(?:[\w:]+(?:{ANGLE})?\s*(?:{PAREN}|\{{[^{{}}]*\}})(?:\.\.\.)?\s*,?\s*)+)?\{{'
c_name = r'(?-i)(?:operator\s*(?:\(\)|[^\s(]+|[\w ]+?)|~?[A-Za-z_]\w*)(?=\s*\()'
def java_members(typed):
    return rf'(?-i){LINE}(?:@\w[\w.]*(?:{PAREN})?\s*)*(?:(?:public|protected|private|static|final|abstract|synchronized|native|default|strictfp|internal|virtual|override|sealed|async|unsafe|extern|partial|new|readonly)\s+)*(?:{ANGLE}\s*)?(?:(?!(?:return|new|throw|else|await|yield|case|goto|using|in|is|as|record|class|struct|interface|enum)\b)[\w.]+\??(?:{ANGLE})?[\w.]*(?:{BRACK})*\??\s+){typed}{C_NOT}[A-Za-z_]\w*(?:{ANGLE})?\s*{PAREN}\s*(?:throws\s+[\w.,\s]+|where\s+[^{{;]+|:\s*(?:base|this)\s*{PAREN})?\s*'
java_member = java_members('?') + r'(?=\{|=>)|' + java_members('')[5:] + r'(?=;)'
body_name = rf'(?-i)[A-Za-z_]\w*(?=\s*(?:{ANGLE})?\s*\()'
JS_ID = r'[A-Za-z_$][\w$]*'
js_function = rf'(?-i)(?:\bfunction\b{S}\*?\s*{JS_ID}\s*(?:{ANGLE})?\s*\(|\b(?:const|let|var)\s+{JS_ID}\s*(?::[^=\n]+)?=\s*(?:async\s*)?(?:function\b|{PAREN}\s*(?::[^=\n]+)?=>|{JS_ID}\s*=>))'
js_name = [rf'(?-i)(?:function\b{S}\*?\s*|(?:const|let|var)\s+)\K{JS_ID}']
js_member = rf'(?-i){LINE}(?:(?:public|private|protected|static|readonly|abstract|override|async|get|set|declare)\s+)*\*?\s*{C_NOT}#?{JS_ID}\s*(?:{ANGLE})?\s*{PAREN}\s*(?::[^;{{\n]+)?\s*\{{'
js_class = rf'(?-i)\bclass\s+{JS_ID}[^{{;()]*\{{'
RULES = {
 'c': lang(CC, c_function, [c_name]),
 'cpp': lang(CC, c_function, [c_name], [r'(?-i)[A-Za-z_]\w*(?=(?:<[^<>]*>)?::(?:~?\w+|operator[^(]*)\s*\()'], rf'(?-i)^{S}(?:template\s*{ANGLE}\s*)?(?:class|struct|union)\s+(?:\[\[.*?\]\]\s*)?(?:\w+\s+)?[A-Za-z_]\w*(?:{ANGLE})?\s*(?:final\s*)?(?::[^;{{()]*)?\{{', [r'(?-i)[A-Za-z_]\w*(?:<[^{]*>)?(?=\s*(?:final\s*)?(?::(?!:)[^{]*)?\{)'], member=c_function, member_name=[c_name]),
 'objc': lang(CC, rf'(?-i)^{S}[-+]\s*\([^)\n]*\)[^;{{]*(?=\s*[;{{])|' + c_function[5:], [r'(?-i)^\s*[-+]\s*\([^)\n]*\)\s*\K.*|[A-Za-z_]\w*(?=\s*\()'], None, r'(?-i)^@(?:implementation|interface|protocol)\s+\w+.*?^@end', [r'(?-i)@\w+\s+\K\w+'], None, rf'(?-i)^{S}[-+]\s*\([^)\n]*\)[^;{{]*(?=\s*[;{{])', [r'\)\s*\K.*']),
 'java': lang(CC, None, None, None, rf'(?-i)^{S}(?:@\w[\w.]*(?:{PAREN})?\s*)*(?:(?:public|protected|private|static|final|abstract|sealed|non-sealed|strictfp)\s+)*(?:class|interface|enum|record|@interface)\s+\w+[^;{{]*\{{', [r'(?-i)\b(?:class|interface|enum|record)\s+\K\w+'], member=java_member, member_name=[body_name]),
 'cs': lang(CC, None, None, None, rf'(?-i)^{S}(?:\[[^\]\n]*\]\s*)*(?:(?:public|protected|private|internal|static|sealed|abstract|partial|readonly|ref|unsafe|file|new)\s+)*(?:class|interface|struct|enum|record(?:\s+(?:class|struct))?)\s+\w+[^;{{]*\{{', [r'(?-i)\b(?:class|interface|struct|enum|record)\s+(?!class\b|struct\b)\K\w+(?:<[^>{]*>)?'], member=java_member, member_name=[body_name]),
 'javascript.js': lang(CC, js_function, js_name, None, js_class, [rf'(?-i)class\s+\K{JS_ID}'], member=js_member, member_name=[rf'(?-i)#?{JS_ID}(?=\s*(?:{ANGLE})?\s*\()']),
 'typescript': lang(CC, js_function, js_name, None, rf'(?-i)\b(?:class|interface|namespace|enum)\s+{JS_ID}[^{{;()=]*\{{', [rf'(?-i)(?:class|interface|namespace|enum)\s+\K{JS_ID}'], member=js_member + '|' + js_member[5:].replace(r'(?::[^;{\n]+)?\s*\{', r':[^;{\n]+;') + '|' + js_function[5:], member_name=[rf'(?-i)(?:function\s*\*?\s*|(?:const|let|var)\s+)\K{JS_ID}|#?{JS_ID}(?=\s*(?:{ANGLE})?\s*\()']),
 'coffeescript': lang(r'###.*?###|#[^\n]*', rf'(?-i)^{S}@?{JS_ID}\s*[:=]\s*(?:{PAREN}\s*)?[-=]>', [rf'(?-i){JS_ID}(?=\s*[:=])'], None, rf'(?-i)^([ \t]*)class\s+{JS_ID}[^\n]*(?:\n(?:\1[ \t]+[^\n]*|[ \t\r]*(?=\n|\Z)))*', [rf'class\s+\K{JS_ID}'], None, rf'(?-i)^{S}@?{JS_ID}\s*[:=]\s*(?:{PAREN}\s*)?[-=]>', [rf'(?-i){JS_ID}(?=\s*[:=])']),
 'actionscript': lang(CC, rf'(?-i)\bfunction\s+(?:[gs]et\s+)?\w+\s*{PAREN}', [last_word()], None, r'(?-i)\b(?:class|interface)\s+\w+[^;{]*\{', [r'(?:class|interface)\s+\K\w+'], member=rf'(?-i)\bfunction\s+(?:[gs]et\s+)?\w+\s*{PAREN}', member_name=[last_word()]),
 'php': lang(rf'/\*.*?\*/|(?://|#(?!\[))[^\n]*', rf'\bfunction\s+&?\s*\w+\s*{PAREN}', [last_word()], None, r'^[ \t]*(?:(?:abstract|final|readonly)\s+)*(?:class|interface|trait|enum)\s+\w+[^;{]*\{', [r'(?:class|interface|trait|enum)\s+\K\w+'], member=rf'\bfunction\s+&?\s*\w+\s*{PAREN}', member_name=[last_word()]),
 'go': lang(CC, rf'(?-i)^func\s*(?:\([^)]*\)\s*)?\w+(?:{BRACK})?\s*\(', [r'(?-i)\w+(?=\s*(?:\[[^\]]*\])?\s*\($)'], [r'(?-i)^func\s*\([^)]*\)', r'\w+(?=\s*(?:\[[^\]]*\])?\s*\))']),
 'rust': lang(CC, r'(?-i)\bfn\s+\w+', [r'fn\s+\K\w+'], None, r'(?-i)^[ \t]*(?:pub(?:\([^)]*\))?\s+)?(?:unsafe\s+)?(?:impl|trait|mod)\b[^;{]*\{', [r'(?-i)(?:impl|trait|mod)\b\s*(?:<[^{]*?>\s+)?\K[^{]*?(?=\s*(?:\bwhere\b|\{))'], member=r'(?-i)\bfn\s+\w+', member_name=[r'fn\s+\K\w+']),
 'swift': lang(CC, r'(?-i)\b(?:func\s+[^\s(<]+|init\??|deinit)(?=\s*[(<{])', [r'(?-i)(?:func\s+)?\K[^\s]+$'], None, r'(?-i)\b(?:class|struct|enum|extension|protocol|actor)\s+(?!func\b|var\b|let\b)[\w.]+[^;{()]*\{', [r'(?:class|struct|enum|extension|protocol|actor)\s+\K[\w.]+'], member=r'(?-i)\b(?:func\s+[^\s(<]+|init\??|deinit)(?=\s*[(<{])', member_name=[r'(?-i)(?:func\s+)?\K[^\s]+$']),
 'd': lang(r'/\*.*?\*/|/\+.*?\+/|//[^\n]*', c_function, [c_name], None, r'(?-i)^[ \t]*(?:\w+\s+)*(?:class|struct|interface|union)\s+\w+[^;{]*\{', [r'(?:class|struct|interface|union)\s+\K\w+'], member=c_function, member_name=[c_name]),
 'python': lang(r'"""(?:\\.|.)*?"""|' + r"'''(?:\\.|.)*?'''" + r'|#[^\n]*', r'(?-i)^[ \t]*(?:async\s+)?def\s+\w+', [r'def\s+\K\w+'], None, r'(?-i)^([ \t]*)class\s+\w+[^\n]*(?:\n(?:\1[ \t]+[^\n]*|[ \t\r]*(?=\n|\Z)|[ \t]*[)\]}#][^\n]*))*', [r'class\s+\K\w+'], None, r'(?-i)^[ \t]*(?:async\s+)?def\s+\w+', [r'def\s+\K\w+']),
 'gdscript': lang(r'#[^\n]*', r'(?-i)^[ \t]*(?:@\w+\s+)*(?:static\s+)?func\s+\w+', [r'func\s+\K\w+'], None, r'(?-i)^([ \t]*)class\s+\w+[^\n]*:[^\n]*(?:\n(?:\1[ \t]+[^\n]*|[ \t\r]*(?=\n|\Z)))*', [r'class\s+\K\w+'], None, r'(?-i)^[ \t]*(?:static\s+)?func\s+\w+', [r'func\s+\K\w+']),
 'nim': lang(r'#\[.*?\]#|#[^\n]*', r'^[ \t]*(?:proc|func|method|iterator|template|macro|converter)\s+(?:\w+|`[^`\n]+`)', [r'\s\K(?:\w+|`[^`]+`)$']),
 'ruby': lang(r'^=begin\b.*?^=end\b|#(?!\{)[^\n]*', r"(?-i)^[ \t]*(?:(?:private|public|protected)\s+)?def\s+(?:self\.)?[^\s(;]+", [r'(?-i)def\s+\K(?:self\.)?[^\s(;]+'], None, r'(?-i)^([ \t]*)(?:class|module)\s+[A-Z][\w:]*.*?^\1end\b', [r'(?:class|module)\s+\K[\w:]+'], None, r"(?-i)^[ \t]*(?:(?:private|public|protected)\s+)?def\s+(?:self\.)?[^\s(;]+", [r'(?-i)def\s+\K(?:self\.)?[^\s(;]+']),
 'perl': lang(r'^=\w+.*?^=cut\b|(?<![$\\])#[^\n]*', r'(?-i)^[ \t]*(?:my\s+)?sub\s+[\w:\']+', [r"sub\s+(?:\w+(?:::|'))*\K\w+"], [r"sub\s+\K\w+(?:::\w+)*(?=::\w+\s*$)"]),
 'raku': lang(r'^=begin\b.*?^=end\b[^\n]*|#[^\n]*', r"(?-i)^[ \t]*(?:(?:my|our|multi|proto|only)\s+)*(?:sub|method|submethod|token|rule|regex)\s+!?[\w'-]+", [r"!?[\w'-]+$"], None, r"(?-i)^[ \t]*(?:(?:my|our)\s+)?(?:class|role|grammar|module|package)\s+[\w:'-]+[^;{]*\{", [r"(?:class|role|grammar|module|package)\s+\K[\w:'-]+"], member=r"(?-i)\b(?:(?:my|our|multi|proto|only)\s+)*(?:sub|method|submethod|token|rule|regex)\s+!?[\w'-]+", member_name=[r"!?[\w'-]+$"]),
 'lua': lang(r'--\[(=*)\[.*?\]\1\]|--[^\n]*', r'(?-i)\bfunction\s+[\w.:]+|(?:\blocal\s+)?\b[\w.]+\s*=\s*function\b', [r'(?-i)function\s+\K[\w.:]+|[\w.]+(?=\s*=)']),
 'bash': lang(r'(?<![$\w\\{])#[^\n]*', r'^[ \t]*(?:function\s+[\w:.-]+\s*(?:\(\s*\))?|[\w:.-]+\s*\(\s*\))\s*[{(]', [r'(?:^\s*function\s+)?\K[\w:.-]+']),
 'batch': lang(r'^[ \t]*(?:::|@?rem\b)[^\n]*', r'^[ \t]*:(?!:)[^\s:]+', [r'[^\s:]+']),
 'powershell': lang(r'<#.*?#>|#[^\n]*', r'\b(?:function|filter|workflow)\s+(?:\w+:)?[\w-]+', [r'[\w-]+$'], None, r'^[ \t]*(?:class|enum)\s+\w+[^{;]*\{', [r'(?:class|enum)\s+\K\w+'], member=rf'{LINE}(?:(?:static|hidden)\s+)*(?:{BRACK}\s*)?{C_NOT}\w+\s*{PAREN}\s*(?=\{{)', member_name=[last_word()]),
 'css': lang(r'/\*.*?\*/', r'[^\s{};@/][^{};]*(?=\{)|@(?:media|keyframes|font-face|supports|container|layer|page|property)\b[^{};]*(?=\{)', [r'.+']),
 'ini': lang(r'^[ \t]*[;#][^\n]*', r'^[ \t]*\[[^\]\n]+\]', [r'\[\K[^\]]+']),
 'props': lang(r'^[ \t]*[;#!][^\n]*', r'^[ \t]*\[[^\]\n]+\]', [r'\[\K[^\]]+']),
 'toml': lang(r'#[^\n]*', r'^[ \t]*\[\[?[^\]\n]+\]\]?', [r'\[\[?\K[^\]]+']),
 'registry': lang(r'^[ \t]*;[^\n]*', r'^\[[^\]\n]+\]', [r'\[\K[^\]]+']),
 'inno': lang(r'^[ \t]*(?:;|//)[^\n]*|\{(?!#).*?\}', r'^[ \t]*(?:\[\w+\]|(?:function|procedure)\s+\w+)', [r'\w+(?=\]?$)']),
 'makefile': lang(r'#[^\n]*', r'^(?![ \t.#])[^\s:=#][^:=#\n]*::?(?!=)', [r'[^:]+(?=:)']),
 'cmake': lang(r'#\[(=*)\[.*?\]\1\]|#[^\n]*', r'^[ \t]*(?:function|macro|add_executable|add_library|add_custom_target|project)\s*\(\s*[^\s)]+', [r'\(\s*\K\S+']),
 'nsis': lang(r'/\*.*?\*/|^[ \t]*[;#][^\n]*', r'^[ \t]*(?:Function|Section|SectionGroup|!macro)[ \t]+(?:/\w+[ \t]+)?(?:"[^"\n]*"|[^\s"]+)', [r'(?:/\w+[ \t]+|\w[ \t]+)\K(?!/)\S.*', r'[^"]+']),
 'sql': lang(r'/\*.*?\*/|--[^\n]*', r'^[ \t]*(?:create|alter)\s+(?:or\s+(?:replace|alter)\s+)?(?:(?:temp|temporary|unique|materialized|global|clustered|nonclustered|editionable)\s+)*(?:table|view|function|procedure|proc|trigger|index|package(?:\s+body)?|type|sequence|schema)\s+(?:if\s+(?:not\s+)?exists\s+)?[\w.\[\]"`]+', [r'[\w.\[\]"`]+$']),
 'pascal': lang(r'\{.*?\}|\(\*.*?\*\)|//[^\n]*', r'^[ \t]*(?:class\s+)?(?:procedure|function|constructor|destructor|operator)\s+[\w.]+\b(?=(?:(?!^[ \t]*(?:class\s+)?(?:procedure|function|constructor|destructor|implementation)\b).)*?\bbegin\b)', [r'(?:\w+\.)*\K\w+$'], [r'\w+(?=\.\w+$)']),
 'vb': lang(r"'[^\n]*|^[ \t]*rem\b[^\n]*", r'^[ \t]*(?:(?:public|private|friend|protected|shared|overrides|overridable|overloads|static|async|default|readonly|partial|shadows|mustoverride|notoverridable|iterator)\s+)*(?:sub|function|property(?:\s+(?:get|let|set))?|operator)\s+\w+', [r'\w+$'], None, r'^[ \t]*(?:(?:public|private|friend|protected|partial|mustinherit|notinheritable|shadows)\s+)*(class|module|structure|interface)\s+\w+.*?^[ \t]*end\s+\1\b', [r'(?:class|module|structure|interface)\s+\K\w+'], None, r'^[ \t]*(?:(?:public|private|friend|protected|shared|overrides|overridable|overloads|static|async|default|readonly|partial|shadows|mustoverride|notoverridable|iterator)\s+)*(?:sub|function|property(?:\s+(?:get|let|set))?|operator)\s+\w+', [r'\w+$']),
 'freebasic': lang(r"/'.*?'/|'[^\n]*", r'^[ \t]*(?:(?:private|public|static)\s+)*(?:sub|function|constructor|destructor|property|operator)\s+[\w.]+', [r'[\w.]+$']),
 'autoit': lang(r'^[ \t]*#(?:cs|comments-start)\b.*?^[ \t]*#(?:ce|comments-end)\b|;[^\n]*', r'^[ \t]*(?:volatile\s+)?func\s+\w+', [r'\w+$']),
 'fortran': lang(r'![^\n]*', r'^[ \t]*(?!end\b)(?:[\w()=*, \t]+[ \t])?(?:subroutine|function|program|module(?!\s+procedure))[ \t]+\w+', [r'\w+$']),
 'fortran77': lang(r'^[cC*][^\n]*|![^\n]*', r'^[ \t]{6,}(?!end\b)(?:[\w()=*, \t]+[ \t])?(?:subroutine|function|program)[ \t]+\w+', [r'\w+$']),
 'ada': lang(r'--[^\n]*', r'^[ \t]*(?:(?:overriding|not\s+overriding)\s+)?(?:procedure|function|task(?:\s+body)?|protected(?:\s+body)?|package(?:\s+body)?)\s+[\w.]+', [r'[\w.]+$']),
 'vhdl': lang(r'--[^\n]*', r'^[ \t]*(?:entity\s+\w+|architecture\s+\w+\s+of\s+\w+|package(?:\s+body)?\s+\w+|(?:pure\s+|impure\s+)?function\s+\w+|procedure\s+\w+|component\s+\w+|\w+\s*:\s*(?:postponed\s+)?process\b)', [r'^\s*(?:(?:entity|architecture|package(?:\s+body)?|(?:pure\s+|impure\s+)?function|procedure|component)\s+)?\K\w+']),
 'verilog': lang(CC, r'^[ \t]*(?:module|macromodule|interface|program|package|class|(?:virtual\s+)?(?:static\s+|automatic\s+)?(?:task|function))\b(?!\s*;)[^;(#]*(?=[;(#])', [r'\w+(?=\s*$)']),
 'haskell': lang(r'\{-.*?-\}|--[^\n]*', r"(?-i)^(?:[a-z_][\w']*(?:\s*,\s*[a-z_][\w']*)*|\([^\w\s()]+\))\s*::", [r"[^:]+(?=\s*::)"]),
 'caml': lang(r'\(\*.*?\*\)', r"(?-i)^[ \t]*(?:let(?:\s+rec)?|and)\s+[a-z_][\w']*(?=\s+[^=:\s]|\s*=\s*fun\b)", [r"[\w']+$"]),
 'erlang': lang(r'%[^\n]*', r"(?-i)^(?:[a-z][\w@]*|'[^'\n]+')\s*\([^\n]*\)\s*(?:when\b[^\n]*)?->", [r"^(?:[\w@]+|'[^']+')"]),
 'lisp': lang(r'#\|.*?\|#|;[^\n]*', r'^[ \t]*\((?:defun|defmacro|defmethod|defgeneric|defclass|defstruct|define-\w+|defvar|defparameter|defconstant)\s+[^\s()]+', [r'\S+$']),
 'scheme': lang(r'#\|.*?\|#|;[^\n]*', r'^[ \t]*\((?:define|define-syntax|define-record-type)\s+\(?[^\s()]+', [r'[^\s(]+$']),
 'tcl': lang(r'^[ \t]*#[^\n]*', r'^[ \t]*(?:proc|method|oo::class\s+create|namespace\s+eval)\s+[^\s{]+', [r'\S+$']),
 'matlab': lang(r'%\{.*?%\}|%[^\n]*', r'^[ \t]*(?:function\s+(?:(?:\[[^\]]*\]|\w+)\s*=\s*)?[\w.]+|classdef\s+(?:\([^)]*\)\s*)?\w+)', [r'[\w.]+$']),
 'r': lang(r'#[^\n]*', r'(?-i)[\w.]+\s*(?:<<?-|=)\s*(?:function\s*\(|\\\()', [r'^[\w.]+']),
 'sas': lang(r'/\*.*?\*/', r'^[ \t]*(?:%macro\s+\w+|proc\s+\w+|data\s+[\w.]+)', [r'\S+$']),
 'cobol': lang(r'^.{6}[*/][^\n]*|\*>[^\n]*', r'^(?:.{6} |[ \t]{0,7})(?:PROGRAM-ID\.[ \t]*[\w-]+|(?!(?:PROGRAM-ID|END-|EXIT|GOBACK|STOP|ELSE|CONTINUE)\b)[A-Z0-9][\w-]*(?:[ \t]+(?:SECTION|DIVISION))?)[ \t]*\.', [r'(?:^.{6} )?\s*\K(?:PROGRAM-ID\.\s*[\w-]+|[\w-]+(?:\s+(?:SECTION|DIVISION))?)']),
 'asm': lang(r';[^\n]*', r'^[ \t]*[A-Z_.$?@][\w.$?@]*(?::|[ \t]+proc\b)', [r'[\w.$?@]+']),
 'hollywood': lang(r'/\*.*?\*/|;[^\n]*', r'^[ \t]*(?:local\s+)?function\s+[\w.:]+', [r'[\w.:]+$']),
 'baanc': lang(r'\|[^\n]*', r'^[ \t]*function\s+(?:extern\s+)?(?:\w+\s+)*?[\w.]+\s*\(', [r'[\w.]+(?=\s*\()']),
 'latex': lang(r'(?<!\\)%[^\n]*', r'\\(?:part|chapter|(?:sub){0,2}section|(?:sub)?paragraph)\*?\s*(?:\[[^\]]*\]\s*)?' + nest(r'\{', r'\}'), [r'\{\K.*(?=\}$)']),
 'tex': lang(r'(?<!\\)%[^\n]*', r'\\(?:def|gdef|edef|xdef|let|newcommand\*?|renewcommand\*?|section|chapter|subsection|starttext|start\w+)\s*\{?\s*\\?[^\s{}#\[\]\\]+', [r'[^\s{\\]+$']),
 'markdown': lang(r'^(```+|~~~+)[^\n]*\n.*?^\1[`~]*[ \t]*$|<!--.*?-->', r'^#{1,6}[ \t]+[^\n]+|^(?![-=>#*+ \t])[^\n]+\n(?:=+|-+)[ \t]*$', [r'^#*[ \t]*\K[^\n]+?(?=[ \t]*#*[ \t]*(?:\n|$))']),
 'txt2tags': lang(r'^%[^\n]*', r'^(={1,5}|\+{1,5})[^=+\n][^\n]*?\1', [r'[^=+]+']),
 'yaml': lang(r'(?:^|(?<=\s))#[^\n]*', r"^(?![\s#-])[^:#\n]+:(?=\s|$)", [r'^.*(?=:)']),
 'html': lang(r'<!--.*?-->', r'<h([1-6])\b[^>]*>.*?</h\1>|<(?!/)[a-z][\w-]*\b[^>]*?\sid\s*=\s*(?:"[^"]+"|\'[^\']+\')', [r"<h\d[^>]*>\s*\K.*(?=\s*</h)|\sid\s*=\s*[\"']\K[^\"']+"]),
 'xml': lang(r'<!--.*?-->|<!\[CDATA\[.*?\]\]>', r'<(?![/?!])[\w:.-]+\b[^<>]*?\s(?:x:)?(?:name|id|key)\s*=\s*(?:"[^"]+"|\'[^\']+\')', [r"\s(?:x:)?(?:name|id|key)\s*=\s*[\"']\K[^\"']+"]),
}
RULES['mssql'] = RULES['sql']; RULES['asp'] = RULES['vb']; RULES['javascript'] = RULES['javascript.js']; RULES['purebasic'] = lang(r';[^\n]*', r'^[ \t]*(?:procedure(?:c|dll|cdll)?|macro)(?:\.\w+)?\s+\*?\w+', [r'\w+$'])

def main():
    shutil.rmtree(folder, ignore_errors=True); folder.mkdir(parents=True); A = lambda k, v: f' {k}={quoteattr(v)}' if v else ''
    def names(tag, step, exprs, pad): return f'{pad}<{tag}>\n' + ''.join(f'{pad}  <{step}{A("expr", e)}/>\n' for e in exprs) + f'{pad}</{tag}>\n' if exprs else ''
    for n, r in RULES.items():
        x = f'<?xml version="1.0" encoding="UTF-8"?>\n<NotepadPlus>\n  <functionList>\n    <parser displayName="{n}" id="{n}"{A("commentExpr", r["comment"])}>\n'
        if r['header']:
            o, c = r['marks'] or (None, None); x += f'      <classRange{A("mainExpr", r["header"])}{A("openSymbole", o)}{A("closeSymbole", c)}>\n' + names('className', 'nameExpr', r['header_name'], '        ')
            if r['member']: x += f'        <function{A("mainExpr", r["member"])}>\n' + names('functionName', 'funcNameExpr', r['member_name'], '          ') + '        </function>\n'
            x += '      </classRange>\n'
        if r['function']: x += f'      <function{A("mainExpr", r["function"])}>\n' + names('functionName', 'nameExpr', r['name'], '        ') + names('className', 'nameExpr', r['owner'], '        ') + '      </function>\n'
        (folder/f'{n}.xml').write_text(x + '    </parser>\n  </functionList>\n</NotepadPlus>\n', encoding='utf-8')
    print(len(RULES), 'languages')
main()
