"""Writes src/Caret/Data/styles.json (what every lexer can colour) and src/Caret/Data/themes.json (the colours).

Usage: python tools/styles.py <folder with the SciTE sources> <folder with highlight.js>

The style numbers come from Lexilla's header (licenses/SciTE.txt). The palettes other than Default and Dark are Base16
schemes (licenses/Themes.txt), read from the files that highlight.js has for them. What each part of a language looks like
and the Default and Dark palettes were made for Bracepad."""
import json, re, sys
from pathlib import Path

data = Path(__file__).resolve().parent.parent/'src/Caret/Data'

# The styles that show the lexer's keyword lists, in the order of the lists.
WORDS = {k: v.split() for k, v in {
 'cpp': 'WORD WORD2 COMMENTDOCKEYWORD GLOBALCLASS', 'ada': 'WORD', 'asm': 'CPUINSTRUCTION MATHINSTRUCTION REGISTER DIRECTIVE DIRECTIVEOPERAND EXTINSTRUCTION',
 'asn1': 'KEYWORD ATTRIBUTE DESCRIPTOR TYPE', 'hypertext.html': 'TAG SGML_COMMAND', 'hypertext.javascript': 'KEYWORD', 'hypertext.php': 'WORD', 'hypertext.asp': 'WORD', 'xml': 'SGML_COMMAND',
 'au3': 'KEYWORD FUNCTION MACRO SENT PREPROCESSOR SPECIAL EXPAND UDF', 'avs': 'KEYWORD FILTER PLUGIN FUNCTION CLIPPROP USERDFN', 'baan': 'WORD WORD2 WORD3 WORD4 WORD5 WORD6 WORD7 WORD8 WORD9',
 'bash': 'WORD', 'batch': 'WORD COMMAND', 'blitzbasic': 'KEYWORD KEYWORD2 KEYWORD3 KEYWORD4', 'freebasic': 'KEYWORD KEYWORD2 KEYWORD3 KEYWORD4', 'purebasic': 'KEYWORD KEYWORD2 KEYWORD3 KEYWORD4', 'vb': 'KEYWORD KEYWORD2 KEYWORD3 KEYWORD4',
 'caml': 'KEYWORD KEYWORD2 KEYWORD3', 'cmake': 'COMMANDS PARAMETERS USERDEFINED', 'COBOL': 'WORD WORD2 WORD3', 'coffeescript': 'WORD WORD2 - GLOBALCLASS', 'csound': 'OPCODE HEADERSTMT USERKEYWORD',
 'css': 'IDENTIFIER PSEUDOCLASS IDENTIFIER2 IDENTIFIER3 PSEUDOELEMENT EXTENDED_IDENTIFIER EXTENDED_PSEUDOCLASS EXTENDED_PSEUDOELEMENT', 'd': 'WORD WORD2 COMMENTDOCKEYWORD TYPEDEF WORD5 WORD6 WORD7',
 'erlang': 'KEYWORD BIFS PREPROC MODULES_ATT COMMENT_DOC COMMENT_DOC_MACRO', 'escript': 'WORD WORD2 WORD3', 'fcST': 'KEYWORD TYPE FUNCTION FB VARS PRAGMAS', 'forth': 'CONTROL KEYWORD DEFWORD PREWORD1 PREWORD2 STRING',
 'fortran': 'WORD WORD2 WORD3', 'f77': 'WORD WORD2 WORD3', 'gdscript': 'WORD WORD2', 'gui4cli': 'GLOBAL EVENT ATTRIBUTE CONTROL COMMAND', 'haskell': 'KEYWORD', 'hollywood': 'KEYWORD STDAPI PLUGINAPI PLUGINMETHOD',
 'inno': 'SECTION KEYWORD PARAMETER PREPROC KEYWORD_PASCAL KEYWORD_USER', 'json': 'KEYWORD LDKEYWORD', 'kix': 'KEYWORD FUNCTIONS MACRO', 'lisp': 'KEYWORD KEYWORD_KW', 'lua': 'WORD WORD2 WORD3 WORD4 WORD5 WORD6 WORD7 WORD8',
 'matlab': 'KEYWORD', 'mmixal': 'OPCODE_VALID REGISTER SYMBOL', 'mssql': 'STATEMENT DATATYPE SYSTABLE GLOBAL_VARIABLE FUNCTION STORED_PROCEDURE OPERATOR', 'nim': 'WORD', 'nncrontab': 'SECTION KEYWORD MODIFIER',
 'nsis': 'FUNCTION VARIABLE LABEL USERDEFINED', 'oscript': 'KEYWORD CONSTANT OPERATOR TYPE FUNCTION OBJECT', 'pascal': 'WORD', 'perl': 'WORD', 'ps': 'KEYWORD', 'powershell': 'KEYWORD CMDLET ALIAS FUNCTION USER1 COMMENTDOCKEYWORD',
 'python': 'WORD WORD2', 'r': 'KWORD BASEKWORD OTHERKWORD', 'raku': 'WORD FUNCTION TYPEDEF', 'rebol': 'WORD WORD2 WORD3 WORD4 WORD5 WORD6 WORD7 WORD8', 'ruby': 'WORD', 'rust': 'WORD WORD2 WORD3 WORD4 WORD5 WORD6 WORD7',
 'sas': 'MACRO_KEYWORD BLOCK_KEYWORD MACRO_FUNCTION STATEMENT', 'smalltalk': 'SPEC_SEL', 'spice': 'KEYWORD KEYWORD2 KEYWORD3', 'sql': 'WORD WORD2 COMMENTDOCKEYWORD SQLPLUS USER1 USER2 USER3 USER4',
 'tcl': 'WORD WORD2 WORD3 WORD4 EXPAND WORD5 WORD6 WORD7 WORD8', 'tex': 'COMMAND', 'toml': 'KEYWORD', 'verilog': 'WORD WORD2 WORD3 USER', 'vhdl': 'KEYWORD STDOPERATOR ATTRIBUTE STDFUNCTION STDPACKAGE STDTYPE USERWORD',
 'visualprolog': 'KEY_MAJOR KEY_MINOR KEY_DIRECTIVE COMMENT_KEY', 'yaml': 'KEYWORD'}.items()}
GENERAL = 'instre1 instre2 type1 type2 type3 type4 type5 type6 type7'.split(); CLIKE = 'instre1 type1 type2 instre2'.split()
OWN = {'cpp': 8, 'hypertext.html': 8, 'hypertext.javascript': 8, 'hypertext.php': 8, 'hypertext.asp': 8, 'xml': 8, 'bash': 8, 'python': 8, 'gdscript': 8, 'lua': 4, 'r': 8}

# What a style is for, by its name in Lexilla. The first line that fits counts.
ROLES = [(re.compile(p), r) for p, r in [
 (r'^(TAGUNKNOWN|TAG2?|TAGNAME|TAGEND|SCRIPT|SGML_COMMAND|XMLSTART|XMLEND|QUESTION|ASP|ASPAT|TARGET)$', 'tag'), (r'^ATTRIB', 'attribute'),
 (r'ERROR|ILLEGAL|EOL|WRONG|^BAD|UNKNOWN|GARBAGE|DEPRECATED|^IMPORTANT$|REMOVED_PATCH|DELETE', 'error'),
 (r'DOCKEYWORD|COMMENT_KEY|COMMENT_WORD|TASKMARKER', 'docword'), (r'COMMENT.*DOC|DOC_COMMENT|^DOC|^POD|BANG|DSC_', 'doc'), (r'COMMENT|^HIDE$|^DATASECTION$|^AFTER_LABEL$', 'comment'),
 (r'REGEX|REGSUBST|STRING_QR|XLAT|ESCAPE|^FORMAT|_VAR$|STRINGVAR|STRING_VAR|COMPLEX_VARIABLE|^ENTITY$|SGML_ENTITY|SUBSTITUTION|^EXPAND$|INLINE_EXPANSION|PLACEHOLDER|EMBEDDED', 'escape'),
 (r'^HEADER\d?$|^SECTION(DEF|GROUP)?$|^SUBSECTIONDEF$|^TABLE$|^PREFACE$', 'heading'), (r'^STRONG', 'strong'), (r'^EM\d', 'emphasis'), (r'^CODE', 'string'), (r'^BLOCKQUOTE$|^STRIKEOUT$', 'comment'),
 (r'STRING|CHARACTER|^CHAR$|TRIPLE|QUOTE|^HERE|^BACKTICKS|VERBATIM|TEMPLATELITERAL|^TEXT$|^DEFVAL$|^VALUE$|^CDATA$|PATCH_ADD|^ADDED|ADDITION', 'string'),
 (r'NUMBER|HEX|DATE|^TIME$|UUID|^OID$|^PAIR$|^TUPLE$|^MONEY$|^BINARY$|^LINENUM$|BYTECOUNT|RECCOUNT|DATAADDRESS|^POSITION$', 'number'),
 (r'PREPROC|DIRECTIVE|PRAGMA|MACRO|DECORATOR|ANNOTATION|INCLUDE|IMPORT|DEFINEDEF|WHILEDEF|FOREACHDEF|POSTPROC|OPTION|^RECTYPE$|^MODIFIER$|GROUP_RULE|CHECKSUM', 'directive'),
 (r'OPERATOR|PUNCTUATION|DELIMITER|SYMBOLS|^ASSIGN|BRACE|^GROUP$|^PAREN|KWSEND|^RETURN$|INFIX|LINE_BEGIN|PRECHAR|_ITEM$|HRULE|^ASTERISK$|^RECSTART$', 'operator'),
 (r'^WORD$|^KEYWORD$|^KWORD$|KEY_MAJOR|KEY_MINOR|^STATEMENT$|^CPUINSTRUCTION$|^OPCODE|^CONTROL$|^BLOCK_KEYWORD$|KEYWORD_PASCAL|^INSTR$|^COMMANDS?$|^SHORTCMD$|^SPECIAL$|^WORD_', 'keyword'),
 (r'FUNC|METHOD|DEFNAME|PROC|BIFS|STDAPI|PLUGIN|FILTER|CMDLET|BASEKWORD|SPEC_SEL|^SUB_|^LINK$|CALLABLE|^WORD3$|^KEYWORD3$|MATHINSTRUCTION|EXTINSTRUCTION|HEADERSTMT|DEFWORD|PREWORD', 'function'),
 (r'TYPE|CLASS|STRUCT|MODULE|OBJECT|ALIAS|^WORD2$|^KEYWORD2$|^TAG$|SYSTABLE|DATA$|CAPITAL|INSTANCE$|GRAMMAR|^MU$|^FB$|DOMDEF|TABLE|PACKAGE|KEYWORD_KW|OTHERKWORD|^PSEUDO|^EXTENDED_P', 'type'),
 (r'VARIABLE|SCALAR|ARRAY|HASH|GLOBAL|^VAR|PROPERTY|^PARAM|REGISTER|_NAME$|VALUENAME|^KEY$|^KEYPATH|COLUMN|ENVIRONMENT|^USER|^SELF$|^SUPER$|EVENT|^ID$|^IDENTIFIER[23]$|EXTENDED_IDENTIFIER|CLIPPROP|INPUT|OUTPUT|INOUT|PORT_CONNECT|NODEPATH|POSITIONAL|ASSOCIATIVE|DESCRIPTOR|ADDEDKEY', 'variable'),
 (r'CONSTANT|SYMBOL|LITERAL|BOOL|NIL|LABEL|LIFETIME|ATOM|ENUM|IMMEVAL|REFERENCE|^REF$|ADVERB|SENT|^ISSUE$|^FILE$|^EMAIL$|^URL$|URI|IRI$|^STD|LDKEYWORD|LOCALE|^MATH|^CMDOPT$|DOCUMENT|^DATA_|^WORD\d|^KEYWORD\d', 'constant'),
 (r'^CHANGED$|DIFF_CHANGED|DIFF_MESSAGE', 'variable')]]
def role(lexer, s):
    if lexer == 'css' and s == 'IDENTIFIER': return 'attribute'
    if lexer == 'hypertext.javascript' and s == 'WORD': return 'text'
    if lexer == 'errorlist': return {'DEFAULT': 'text', 'CMD': 'keyword', 'DIFF_CHANGED': 'number', 'DIFF_ADDITION': 'string', 'DIFF_DELETION': 'error', 'DIFF_MESSAGE': 'comment', 'VALUE': 'number', 'ESCSEQ': 'comment', 'ESCSEQ_UNKNOWN': 'comment', 'GCC_EXCERPT': 'string'}.get(s, 'error')
    return next((r for p, r in ROLES if p.search(s)), 'text')

SPLIT = [('COMMENTDOCKEYWORDERROR', 'Unknown word in documentation'), ('COMMENTDOCKEYWORD', 'Word in documentation'), ('DOCKEYWORD', 'Word in documentation'), ('PREPROCESSORCOMMENTDOC', 'Documentation in directive'), ('PREPROCESSORCOMMENT', 'Comment in directive'),
 ('COMMENTLINEDOC', 'Documentation line'), ('COMMENTBLOCKDOC', 'Documentation block'), ('COMMENTDOC', 'Documentation'), ('COMMENTLINEBANG', 'Special line comment'), ('COMMENTLINE', 'Line comment'), ('LINECOMMENT', 'Line comment'), ('COMMENTBLOCK', 'Block comment'), ('BLOCKCOMMENT', 'Block comment'), ('COMMENTSTREAM', 'Block comment'), ('COMMENTBOX', 'Block comment'),
 ('STRINGEOL', 'Unfinished string'), ('CHARACTEREOL', 'Unfinished character'), ('TRIPLEDOUBLE', 'Triple double quotes'), ('TRIPLE', 'Triple quotes'), ('DOUBLESTRING', 'Text in double quotes'), ('SINGLESTRING', 'Text in single quotes'), ('PREPROCESSOR', 'Directive'), ('PREPROC', 'Directive'),
 ('IDENTIFIER', 'Name'), ('GLOBALCLASS', 'Known class'), ('CLASSNAME', 'Class name'), ('DEFNAME', 'Function name'), ('FUNCNAME', 'Function name'), ('ESCAPESEQUENCE', 'Escape sequence'), ('HEXNUMBER', 'Hexadecimal number'), ('BINNUMBER', 'Binary number'), ('HERE', 'Here document'), ('TAGUNKNOWN', 'Unknown tag'), ('ATTRIBUTEUNKNOWN', 'Unknown attribute'),
 ('PROPERTYNAME', 'Property name'), ('LITERALSTRING', 'Long string'), ('PSEUDOCLASS', 'Pseudo-class'), ('PSEUDOELEMENT', 'Pseudo-element'), ('LEXERROR', 'Error'), ('DATATYPE', 'Data type'), ('TEMPLATELITERAL', 'Template string'), ('GLOBALCLASS', 'Known class'), ('OPCODE', 'Instruction'), ('CPUINSTRUCTION', 'Processor instruction'), ('MATHINSTRUCTION', 'Floating-point instruction'), ('EXTINSTRUCTION', 'Extended instruction'), ('STRINGRAW', 'Raw string'), ('DEFAULT', 'Other text')]
VOCAB = 'address annotation array asm assign att bare base begin block box brace bracket byte cap char class clip cmd code compact comment constant count data def default delimiter directive disabled doc dom dot double dq end enum error escape even extended eol field file foreach format func function global group hash header here hex html id if define definition immediate include index inst instr item key kw label lead ldkeyword line link lit literal lq long macro material method module multi name nested no num number object odd op operand option page param path plugin api prefix preword prop property quote quoted raw rec record ref rq section select seq server short single special sq start std stmt stored str string sub system symbol table tag task template type user value var variable verbatim while word world xml sgml cdata asp at keyword val dfn defined triple bang subst end ws eol'.split()
SHORT = {'dq': 'in double quotes', 'sq': 'in single quotes', 'lq': 'in back quotes', 'rq': 'in single quotes', 'def': 'definition', 'var': 'variable', 'param': 'parameter', 'instr': 'instrument', 'rec': 'record', 'att': 'attributes', 'cmd': 'command', 'func': 'function', 'prop': 'property', 'val': 'value', 'num': 'number', 'eol': 'without end', 'stmt': 'statement', 'std': 'standard', 'lead': 'leading', 'ws': 'space', 'kw': 'keyword', 'dfn': 'definition', 'api': 'function', 'dom': 'domain', 'xml': 'XML', 'sgml': 'SGML', 'asp': 'ASP', 'html': 'HTML', 'cdata': 'CDATA', 'doc': 'documentation', 'asm': 'assembly', 'ref': 'reference', 'hex': 'hexadecimal', 'em': 'emphasis', 'pre': 'before', 'post': 'after', 'char': 'character', 'id': 'ID'}
up = lambda t: t[:1].upper() + t[1:]
def split(w):
    """Takes a glued name such as STRINGVAR apart, when all of it is made of known words."""
    best = {0: []}
    for i in range(len(w)):
        if i in best:
            for v in VOCAB:
                if w.startswith(v, i) and (i + len(v) not in best or len(best[i]) + 1 < len(best[i + len(v)])): best[i + len(v)] = best[i] + [v]
    return ' '.join(SHORT.get(v, v) for v in best.get(len(w), [w]))
def label(s):
    parts = [next((t for k, t in SPLIT if p == k or re.fullmatch(k + r'\d', p)), None) or up(split(p.replace('WORD', 'KEYWORD' if re.fullmatch(r'WORD\d?', p) else 'WORD').rstrip('0123456789').lower())) for p in s.split('_')]
    n = re.search(r'\d$', s); t = ' '.join([parts[0]] + [p.lower() if not re.search(r'[A-Z]{2}', p) else p for p in parts[1:]])
    t = re.sub(r'(\d)$', '', t).strip(); return f'{t} {n[0]}' if n else t

ANSI = 'BLACK RED GREEN YELLOW BLUE MAGENTA CYAN WHITE'.split()
ES = {'ES_BLACK': 0, 'ES_RED': 1, 'ES_GREEN': 2, 'ES_BROWN': 3, 'ES_BLUE': 4, 'ES_MAGENTA': 5, 'ES_CYAN': 6, 'ES_GRAY': 7, 'ES_DARK_GRAY': 0, 'ES_BRIGHT_RED': 1, 'ES_BRIGHT_GREEN': 2, 'ES_YELLOW': 3, 'ES_BRIGHT_BLUE': 4, 'ES_BRIGHT_MAGENTA': 5, 'ES_BRIGHT_CYAN': 6, 'ES_WHITE': 7}

def styles(folder):
    root = Path(folder)/'lexilla'; header = (root/'include/SciLexer.h').read_text('latin-1'); defs = [(m[1], int(m[2])) for m in re.finditer(r'#define (SCE_\w+) (\d+)', header)]
    codes = {m[1]: m[2].split() for m in re.finditer(r'^lex \w+=(SCLEX_\w+) (SCE_.*)$', (root/'include/LexicalStyles.iface').read_text('latin-1'), re.M)}
    module = {m[2]: m[1] for f in sorted((root/'lexers').glob('*.cxx')) for m in re.finditer(r'LexerModule\s+\w+\(\s*(SCLEX_\w+)[^;]*?"(\w+)"', f.read_text('latin-1'))}; module['erlang'] = 'SCLEX_ERLANG'
    PARTS = {'hypertext.html': ['SCE_H_', 'SCE_HP_', 'SCE_HPA_'], 'hypertext.javascript': ['SCE_HJ_', 'SCE_HJA_'], 'hypertext.php': ['SCE_HPHP_'], 'hypertext.asp': ['SCE_HB_', 'SCE_HBA_']}
    out = {}
    lexers = dict.fromkeys(l['lexer'] for l in json.loads((data/'languages.json').read_text('utf-8')) if l['lexer'] not in ('null', 'hypertext', 'escseq'))
    for lexer in [*PARTS, *lexers]:
        pre = PARTS.get(lexer) or (['SCE_H_'] if lexer == 'xml' else codes[module[lexer]]); rows = []; words = WORDS.get(lexer, []); classes = CLIKE if lexer == 'cpp' else GENERAL; names = set()
        for p in pre:
            for n, v in defs:
                if not n.startswith(p) or v in (r[1] for r in rows): continue
                s = n[len(p):]
                if s.startswith('UNUSED'): continue
                if lexer == 'errorlist' and s in ES: r = f'ansi{ES[s]}'; t = 'Terminal ' + s[3:].replace('_', ' ').lower()
                else: r = role(lexer, s); t = 'Name' if lexer == 'hypertext.javascript' and s == 'WORD' else label(s)
                if len(pre) > 1 and p != pre[0]: t += {'SCE_HP_': ' in Python', 'SCE_HPA_': ' in Python (server)'}.get(p, ' (server)')
                while t in names: t += ' (other)'
                names.add(t); row = [t, v, r]
                if s in words and p == pre[0] or s in words and lexer.startswith('hypertext.asp'): row.append(classes[words.index(s)])
                rows.append(row)
        missing = [w for w in words if w != '-' and not any(len(r) > 3 and r[3] == classes[words.index(w)] for r in rows)]
        if missing: print('no such style:', lexer, missing)
        out[lexer] = {'styles': rows, **({'own': OWN[lexer]} if lexer in OWN else {})}
    rows = []
    for n, v in ((n, v) for n, v in defs if n.startswith('SCE_ESCSEQ_')):
        s = n.removeprefix('SCE_ESCSEQ_'); bold = s.startswith('BOLD_'); fg, _, bg = s.removeprefix('BOLD_').partition('_')
        r = '/'.join(x for x in (f'ansi{ANSI.index(fg)}' if fg in ANSI else 'text', f'ansi{ANSI.index(bg)}' if bg in ANSI else '') if x) if fg in ANSI or bg in ANSI else 'text' if s in ('DEFAULT', 'BOLD_DEFAULT') else 'comment'
        t = s.capitalize() if s in ('IDENTIFIER', 'UNKNOWN') else ('Bold ' if bold else '') + ('text' if fg not in ANSI else fg.lower()) + (f' on {bg.lower()}' if bg in ANSI else ''); rows.append([up(t), v, r + ('+bold' if bold else '')])
    out['escseq'] = {'styles': rows}
    out['searchResult'] = {'label': 'Search results', 'styles': [['Search header', 1, 'heading'], ['File header', 2, 'string'], ['Line number', 3, 'number']]}
    return out

COLOURS = 'page panel select comment dim text bright strong red orange yellow green cyan blue purple brown'.split()
def palette(folder, name):
    t = (Path(folder)/f'styles/base16/{name}.css').read_text('utf-8'); found = dict(re.findall(r'^(base0[0-9A-F])\s+#([0-9a-fA-F]{6})', t, re.M)); author = re.search(r'Author: (.*)', t)[1].strip()
    return {c: found[f'base{i:02X}'].upper() for i, c in enumerate(COLOURS)}, author
BASE16 = [('Bespin', 'bespin'), ('Dracula', 'dracula'), ('Eighties', 'eighties'), ('Gruvbox', 'gruvbox-dark-medium'), ('Gruvbox light', 'gruvbox-light-medium'), ('Mocha', 'mocha'), ('Monokai', 'monokai'), ('Nord', 'nord'), ('Ocean', 'ocean'), ('One dark', 'onedark'), ('One light', 'one-light'),
 ('Solarized', 'solarized-dark'), ('Solarized-light', 'solarized-light'), ('Tomorrow', 'tomorrow'), ('Tomorrow night', 'tomorrow-night'), ('Twilight', 'twilight'), ('Zenburn', 'zenburn')]
own = lambda s: dict(zip(COLOURS, s.split()))
LIGHT = own('FFFFFF F2F5F9 BFDBFA 5D7567 8A8F98 1F2328 3A3F47 000000 B3261E A84A00 7A6200 1E7436 0B7078 1557B0 7B3BA8 8C4A2F')
DARK = own('202020 2B2D31 2F5480 7F9C86 868B93 DADCE0 E8EAED FFFFFF F28B82 F2AE72 E5CC7A 9CCF8D 7CCFD0 82B4FA CFA2F2 D9A38F')
OURS = {'keyword': 'blue', 'type': 'cyan', 'function': 'brown', 'string': 'green', 'directive': 'purple', 'variable': 'text', 'tag': 'blue', 'attribute': 'purple'}
ROLE = {'text': 'text', 'comment': 'comment', 'doc': 'comment', 'docword': 'cyan', 'keyword': 'purple', 'type': 'yellow', 'function': 'blue', 'string': 'green', 'number': 'orange', 'constant': 'orange', 'operator': 'text', 'directive': 'cyan', 'variable': 'red', 'escape': 'cyan', 'tag': 'red',
 'attribute': 'orange', 'heading': 'blue', 'strong': 'text', 'emphasis': 'text', 'error': 'red', 'ansi0': 'dim', 'ansi1': 'red', 'ansi2': 'green', 'ansi3': 'yellow', 'ansi4': 'blue', 'ansi5': 'purple', 'ansi6': 'cyan', 'ansi7': 'bright',
 **{f'own{i + 1}': c for i, c in enumerate('blue green orange purple cyan red yellow brown'.split())}}
# Parts of the editor: text colour, back colour. Names that Notepad++ themes also use, so those themes work here.
PARTS = {'Default Style': ('text', 'page'), 'Global override': ('text', 'page'), 'Current line background colour': ('', 'panel'), 'Selected text colour': ('text', 'select'), 'Multi-selected text color': ('text', 'select'), 'Caret colour': ('text', ''), 'Multi-edit carets color': ('dim', ''),
 'Edge colour': ('select', ''), 'Line number margin': ('dim', 'page'), 'Brace highlight style': ('blue', 'page'), 'Bad brace colour': ('red', 'page'), 'Indent guideline style': ('select', 'page'), 'White space symbol': ('dim', ''), 'Fold': ('dim', 'page'), 'Fold active': ('blue', ''), 'URL hovered': ('blue', ''),
 'EOL custom color': ('dim', ''), 'Non-printing characters custom color': ('orange', ''), 'Smart Highlighting': ('', 'green'), 'Find Mark Style': ('', 'red'), 'Find matches highlight all': ('', 'blue'), 'Tags match highlighting': ('', 'purple'), 'Tags attribute': ('', 'yellow'),
 'Mark Style 1': ('', 'cyan'), 'Mark Style 2': ('', 'orange'), 'Mark Style 3': ('', 'yellow'), 'Mark Style 4': ('', 'purple'), 'Mark Style 5': ('', 'green'), 'Change History modified': ('', 'orange'), 'Change History revert modified': ('', 'yellow'), 'Change History revert origin': ('', 'blue'), 'Change History saved': ('', 'green')}

def main(scite, hljs):
    rows = styles(scite)
    (data/'styles.json').write_text('{\n' + ',\n'.join(f'{json.dumps(k)}: {json.dumps(v)}' for k, v in rows.items()) + '\n}\n')
    themes = [{'name': 'Default', 'colours': LIGHT, 'roles': OURS}, {'name': 'Dark', 'colours': DARK, 'roles': OURS}]
    for n, f in BASE16: c, a = palette(hljs, f); themes.append({'name': n, 'author': a, 'colours': c})
    line = lambda o: json.dumps(o, ensure_ascii=False)
    (data/'themes.json').write_text('{\n"font": "Cascadia Mono", "size": 10,\n"roles": ' + line(ROLE) + ',\n"parts": ' + line({k: list(v) for k, v in PARTS.items()}) + ',\n"themes": [\n' + ',\n'.join(map(line, themes)) + '\n]\n}\n', encoding='utf-8')
    print(sum(len(v['styles']) for v in rows.values()), 'styles,', len(themes), 'themes'); return rows

if __name__ == '__main__': main(*sys.argv[1:])
