"""Writes src/Caret/Data/languages.json: the languages Bracepad knows, with their file types, comments and keywords.

Usage: python tools/languages.py <folder with the SciTE sources>

The table below was written for Bracepad. Most keyword lists come from SciTE's .properties files (scintilla.org, see
licenses/SciTE.txt), which are made for the same lexers; the others are written out in EXTRA."""
import glob, json, re, sys
from pathlib import Path

# name | label | command | lexer | source of the keywords | file types | line comment | block comment | options
# Source: a "file.patterns" name of SciTE. Lists go to the lexer in SciTE's order.
# Options: sub=<style>,<count> (user word lists), tab=<width>[s] (s for spaces), words=<extra word characters>, or a lexer property.
TABLE = r'''
normal|Plain text|46016|null||txt log|||
actionscript|ActionScript|46028|cpp|flash|as jsfl|//|/* */|
ada|Ada|46042|ada|ada|ada ads adb|--||
asm|Assembly|46033|asm|asm|asm inc|;||fold.asm.syntax.based=1 fold.asm.comment.multiline=1 fold.asm.comment.explicit=1
asn1|ASN.1|46064|asn1|asn1|asn asn1 mib|--||
asp|ASP|46009|hypertext||asp aspx|'|<!-- -->|
autoit|AutoIt|46044|au3|au3|au3|;|#cs #ce|fold.preprocessor=1
avs|AviSynth|46065|avs|avs|avs avsi|#|/* */|words=#
baanc|Baan C|46059|baan|baan|bc cln|\|||words=$: lexer.baan.styling.within.preprocessor=1 fold.preprocessor=1 fold.baan.syntax.based=1 fold.baan.keywords.based=1 fold.baan.sections=1 fold.baan.inner.level=1
bash|Shell script|46027|bash|bash|sh bsh bash ksh zsh bashrc bash_profile profile zshrc csh|#||
batch|Batch file|46022|batch|batch|bat cmd nt|REM||
blitzbasic|BlitzBasic|46066|blitzbasic|blitzbasic|bb|;||
c|C|46002|cpp||c lex|//|/* */|
caml|OCaml|46040|caml|caml|ml mli mll mly sml thy||(* *)|
cmake|CMake|46048|cmake|cmake|cmake|#|#[[ ]]|
cobol|COBOL|46050|COBOL|COBOL|cob cbl cpy copy cobol|*>||
coffeescript|CoffeeScript|46056|coffeescript||coffee litcoffee|#|### ###|
cpp|C++|46003|cpp||cpp cxx cc c++ h hh hpp hxx h++ inl ipp ixx cppm ino tpp|//|/* */|
cs|C#|46023|cpp||cs csx|//|/* */|
csound|Csound|46069|csound|csound|orc sco csd|;|/* */|
css|CSS|46010|css|*.css|css||/* */|
d|D|46051|d|d|d di|//|/* */|
diff|Diff|46034|diff||diff patch|||
erlang|Erlang|46070|erlang|erlang|erl hrl|%||
errorlist|Error list|46093|errorlist||err|||lexer.errorlist.value.separate=0 lexer.errorlist.escape.sequences=1
escript|ESCRIPT|46071|escript|escript|em|//|/* */|
escseq|Terminal output|46094|escseq||ans ansi|||lexer.escseq.colour.text=1
fcST|IEC Structured Text|46095|fcST||st stx scl|//|(* *)|fold.preprocessor=1
forth|Forth|46072|forth|forth|forth fth 4th|BACKSLASH|( )|words=%-
fortran|Fortran|46026|fortran|f95|f90 f95 f03 f08 f2k f23|!||
fortran77|Fortran 77|46058|f77|f77|f for f77|C||
freebasic|FreeBASIC|46068|freebasic|freebasic|bas bi|'|/' '/|
gdscript|GDScript|46087|gdscript||gd|#||sub=11,8 lexer.gdscript.keywords2.no.sub.identifiers=1 lexer.gdscript.whinge.level=1
go|Go|46089|cpp||go|//|/* */|tab=4
gui4cli|Gui4Cli|46052|gui4cli||gc gui|//|/* */|
haskell|Haskell|46046|haskell|haskell|hs lhs|--|{- -}|
hollywood|Hollywood|46088|hollywood|hollywood|hws|;|/* */|
html|HTML|46005|hypertext|html|html htm shtml shtm xhtml xht hta vue svelte||<!-- -->|
ihex|Intel HEX|46061|ihex||hex|||
ini|INI file|46019|props||ini inf url cfg cnf editorconfig gitconfig gitmodules|;||
inno|Inno Setup|46047|inno|inno|iss isl|;||
java|Java|46004|cpp||java pde|//|/* */|
javascript|Embedded JavaScript|0|cpp|||//|/* */|
javascript.js|JavaScript|46007|cpp||js jsm mjs cjs jsx es6|//|/* */|
json|JSON|46057|json||json jsonc jsonl geojson webmanifest har ipynb|||
json5|JSON5|46085|json||json5|//|/* */|
jsp|JSP|46055|hypertext||jsp jspx|//|<%-- --%>|
kix|KiXtart|46041|kix|kix|kix|;||
latex|LaTeX|46073|latex||tex sty cls ltx dtx|%||
lisp|Lisp|46031|lisp|lisp|lsp lisp el cl|;|#\| \|#|
lua|Lua|46024|lua|lua|lua|--|--[[ ]]|sub=11,4
makefile|Makefile|46018|makefile||mak mk make|#||tab=4
markdown|Markdown|46170|markdown||md markdown mdown mkd||<!-- -->|
matlab|MATLAB|46045|matlab|matlab|m|%|%{ %}|
mmixal|MMIXAL|46074|mmixal|mmixal|mms|%||
mssql|Transact-SQL|46086|mssql||tsql|--|/* */|
nfo|NFO art|46015|null||nfo|||
nim|Nim|46075|nim|nim|nim nims nimble|#|#[ ]#|tab=2s
nncrontab|nnCron tab|46076|nncrontab|nncron|tab spf|#||words=%-
nsis|NSIS|46029|nsis|nsis|nsi nsh|;|/* */|
objc|Objective-C|46014|cpp||mm|//|/* */|
oscript|OScript|46077|oscript|oscript|osx|//|/* */|words=$
pascal|Pascal|46011|pascal|pascal|pas pp dpr dpk lpr|//|{ }|fold.preprocessor=1
perl|Perl|46013|perl|perl|pl pm plx pod t|#||
php|PHP|46008|hypertext||php php3 php4 php5 phps phpt phtml|//|/* */|
postscript|PostScript|46036|ps|ps|ps eps|%||
powershell|PowerShell|46053|powershell|powershell|ps1 psm1 psd1|#|<# #>|
props|Properties file|46035|props||properties conf cf env gitattributes|#||
purebasic|PureBasic|46067|purebasic|purebasic|pb pbi|;||
python|Python|46012|python|py|py pyw pyi pyx pxd pxi|#||sub=11,8 tab=4s fold.quotes.python=1 lexer.python.decorator.attributes=1 lexer.python.identifier.attributes=1
r|R|46054|r|r|r rmd rprofile splus|#||sub=9,8 lexer.r.escape.sequence=1
raku|Raku|46090|raku|raku|raku rakumod rakutest rakudoc p6 pm6 pod6 t6|#||fold.raku.comment.multiline=1 fold.raku.comment.pod=1
rc|Windows resource|46017|cpp|rc|rc rc2 dlg|//|/* */|
rebol|REBOL|46078|rebol|rebol|reb r2 r3|;||words=?!.'+-*&\|=~
registry|Registry file|46079|registry||reg|;||
ruby|Ruby|46037|ruby|rb|rb rbw rake gemspec ru|#|=begin =end|tab=2s
rust|Rust|46080|rust|rust|rs|//|/* */|words=#
sas|SAS|46092|sas||sas|*|/* */|
scheme|Scheme|46032|lisp|scheme|scm smd ss rkt|;|#\| \|#|
smalltalk|Smalltalk|46038|smalltalk|smalltalk|sts||" "|
spice|SPICE|46081|spice|spice|scp cir sp|*||
sql|SQL|46020|sql|sql|sql|--|/* */|
srec|Motorola S-record|46060|srec||mot srec s19 s28 s37|||
swift|Swift|46063|cpp||swift|//|/* */|
tcl|Tcl|46030|tcl|tcl.like|tcl tk itcl exp|#||
tehex|Tektronix HEX|46062|tehex||tek|||
tex|TeX|46025|tex|tex|mkii mkiv mkxl|%||
toml|TOML|46091|toml||toml|#||
txt2tags|txt2tags|46082|txt2tags||t2t|%||
typescript|TypeScript|46084|cpp||ts tsx mts cts|//|/* */|
vb|Visual Basic|46021|vb|vb|vb vba vbs frm|'||
verilog|Verilog|46043|verilog|systemverilog|v vh sv svh|//|/* */|fold.preprocessor=1
vhdl|VHDL|46039|vhdl|vhdl|vhd vhdl|--|/* */|
visualprolog|Visual Prolog|46083|visualprolog|visualprolog|pro i pack ph|%|/* */|
xml|XML|46006|xml||xml xaml xsl xslt xsd xul kml svg mxml xsml wsdl xlf xliff plist csproj vbproj vcxproj props targets config resx nuspec slnx rss atom gml gpx sitemap vcproj csxproj dbproj dproj ilproj wixproj wxs xbl sxbl||<!-- -->|
yaml|YAML|46049|yaml|yaml|yaml yml clang-format clang-tidy|#||tab=2s
'''

W = str.split
# Words after @ or \ in documentation comments, for every language that uses the "cpp" lexer.
DOC = 'abstract async author brief callback category class code copyright date default deprecated details endcode enum example exception extends file function ignore implements inheritdoc internal license link mainpage memberof method module name namespace note override package param post pre private property protected public ref remarks remark requires return returns sa see serial since static struct template test this throws todo tparam type typedef typeParam var version warning'
C = 'break case continue default do else for goto if return sizeof switch while'
CT = 'auto char const double enum extern float inline int long register restrict short signed static struct typedef union unsigned void volatile'
JS = 'as async await break case catch class const continue debugger default delete do else export extends finally for from function get if import in instanceof let new of return set static super switch this throw try typeof var void while with yield'
JST = 'false null true undefined NaN Infinity globalThis Array ArrayBuffer Atomics BigInt BigInt64Array BigUint64Array Boolean DataView Date Error EvalError FinalizationRegistry Float32Array Float64Array Function Generator Int16Array Int32Array Int8Array Intl Iterator JSON Map Math Number Object Promise Proxy RangeError ReferenceError Reflect RegExp Set SharedArrayBuffer String Symbol SyntaxError TypeError URIError Uint16Array Uint32Array Uint8Array Uint8ClampedArray WeakMap WeakRef WeakSet'
VBS = 'and as byref byval call case class const continue dim do each else elseif empty end erase error eqv exit explicit false for function get goto if imp in is let loop me mod new next not nothing null on option or preserve private property public randomize redim rem resume return select set step stop sub then to true until wend while with xor'
# Lists written for Bracepad from the documentation of each language. For the "cpp" lexer: statements first, then types and constants.
EXTRA = {
 'c': [C + ' _Alignas _Alignof _Generic _Static_assert alignas alignof static_assert typeof typeof_unqual', CT + ' _Atomic _BitInt _Bool _Complex _Decimal128 _Decimal32 _Decimal64 _Imaginary _Noreturn _Thread_local bool constexpr false nullptr thread_local true size_t ssize_t ptrdiff_t wchar_t char8_t char16_t char32_t int8_t int16_t int32_t int64_t uint8_t uint16_t uint32_t uint64_t intptr_t uintptr_t intmax_t uintmax_t FILE NULL'],
 'cpp': [C + ' alignas alignof and and_eq asm bitand bitor catch co_await co_return co_yield compl concept const_cast decltype delete dynamic_cast export import module new noexcept not not_eq operator or or_eq reinterpret_cast requires static_assert static_cast throw try typeid using xor xor_eq', CT.replace('restrict ', '') + ' bool char8_t char16_t char32_t class consteval constexpr constinit explicit false final friend mutable namespace nullptr override private protected public template this thread_local true typename virtual wchar_t size_t ptrdiff_t int8_t int16_t int32_t int64_t uint8_t uint16_t uint32_t uint64_t'],
 'cs': ['add alias and as ascending async await base break by case catch checked continue default delegate descending do else equals event explicit extension finally fixed for foreach from get global goto group if implicit in init into is join let lock managed nameof new not on operator or orderby out params partial ref remove return select set sizeof stackalloc switch this throw try typeof unchecked unmanaged unsafe using value when where while with yield', 'abstract bool byte char class const decimal double dynamic enum extern false field file float int interface internal long namespace nint notnull nuint null object override private protected public readonly record required sbyte scoped sealed short static string struct true uint ulong ushort var virtual void volatile'],
 'java': ['assert break case catch continue default do else exports extends finally for goto if implements import instanceof module new open opens package permits provides requires return super switch this throw throws to transitive try uses when while with yield', 'abstract boolean byte char class const double enum false final float int interface long native non-sealed null private protected public record sealed short static strictfp synchronized transient true var void volatile'],
 'objc': [C + ' @autoreleasepool @available @catch @class @compatibility_alias @defs @dynamic @encode @end @finally @implementation @import @interface @optional @package @private @property @protected @protocol @public @required @selector @synchronized @synthesize @throw @try in', CT + ' BOOL Class IMP NO Nil SEL YES _Nonnull _Nullable __autoreleasing __block __bridge __strong __unsafe_unretained __weak assign atomic bool copy false getter id instancetype nil nonatomic nonnull nullable readonly readwrite retain self setter strong super true weak'],
 'javascript': [JS, JST], 'javascript.js': [JS, JST],
 'typescript': [JS + ' abstract accessor asserts declare enum global implements infer interface is keyof module namespace out override package private protected public readonly require satisfies type unique using', JST + ' any bigint boolean never number object string symbol unknown Awaited Capitalize ConstructorParameters Exclude Extract InstanceType Lowercase NonNullable Omit Parameters Partial Pick Readonly Record Required ReturnType ThisType Uncapitalize Uppercase'],
 'go': ['break case chan const continue default defer else fallthrough for func go goto if import interface map package range return select struct switch type var', 'any bool byte comparable complex128 complex64 error false float32 float64 int int16 int32 int64 int8 iota nil rune string true uint uint16 uint32 uint64 uint8 uintptr append cap clear close complex copy delete imag len make max min new panic print println real recover'],
 'swift': ['as associatedtype async await break case catch class consume continue copy default defer deinit didSet do each else enum extension fallthrough for func get guard if import in infix init inout is let macro mutating nonmutating operator postfix precedencegroup prefix protocol repeat rethrows return set some struct subscript super switch throw throws try typealias var where while willSet actor any', 'Any AnyObject Array Bool Character Dictionary Double Error Float Int Int16 Int32 Int64 Int8 Never Optional Result Self Set String UInt UInt16 UInt32 UInt64 UInt8 Void convenience dynamic false fileprivate final indirect internal isolated lazy nil nonisolated open optional override package private public required self sending static true unowned weak'],
 'actionscript': None,
 'asp': [VBS], 'jsp': None,
 'php': ['__class__ __dir__ __file__ __function__ __halt_compiler __line__ __method__ __namespace__ __property__ __trait__ abstract and array as bool break callable case catch class clone const continue declare default die do echo else elseif empty enddeclare endfor endforeach endif endswitch endwhile enum eval exit extends false final finally float fn for foreach from function global goto if implements include include_once instanceof insteadof int interface isset iterable list match mixed namespace never new null object or parent print private protected public readonly require require_once return self static string switch throw trait true try unset use var void while xor yield'],
 'coffeescript': ['and await break by catch class continue delete do else extends finally for from if in instanceof is isnt loop new not of or return super switch then this throw try typeof unless until when while yield', 'false no null off on true undefined yes', '', 'Array Boolean Date Error Function JSON Map Math Number Object Promise RegExp Set String Symbol'],
 'fcST': ['ABSTRACT ACTION AND AT BY CASE CLASS CONFIGURATION CONTINUE DO ELSE ELSIF END_ACTION END_CASE END_CLASS END_CONFIGURATION END_FOR END_FUNCTION END_FUNCTION_BLOCK END_IF END_INTERFACE END_METHOD END_NAMESPACE END_PROGRAM END_REPEAT END_RESOURCE END_STEP END_STRUCT END_TRANSITION END_TYPE END_VAR END_WHILE EXIT EXTENDS FALSE FINAL FOR FROM FUNCTION FUNCTION_BLOCK IF IMPLEMENTS INITIAL_STEP INTERFACE INTERNAL METHOD MOD NAMESPACE NOT NULL OF ON OR OVERRIDE PRIVATE PROGRAM PROTECTED PUBLIC REF REPEAT RESOURCE RETURN STEP STRUCT SUPER TASK THEN THIS TO TRANSITION TRUE TYPE UNTIL USING VAR VAR_ACCESS VAR_CONFIG VAR_EXTERNAL VAR_GLOBAL VAR_INPUT VAR_IN_OUT VAR_OUTPUT VAR_TEMP WHILE WITH XOR', 'ARRAY BOOL BYTE CHAR DATE DATE_AND_TIME DINT DT DWORD INT LDATE LDT LINT LREAL LTIME LTOD LWORD REAL REF_TO SINT STRING TIME TIME_OF_DAY TOD UDINT UINT ULINT USINT WCHAR WORD WSTRING', 'ABS ACOS ADD ASIN ATAN ATAN2 CONCAT COS DELETE DIV EQ EXP EXPT FIND GE GT INSERT LE LEFT LEN LIMIT LN LOG LT MAX MID MIN MOVE MUL MUX NE REPLACE RIGHT ROL ROR SEL SHL SHR SIN SQRT SUB TAN TRUNC', 'CTD CTU CTUD F_TRIG R_TRIG RS SR TOF TON TP', 'CONSTANT NON_RETAIN R_EDGE F_EDGE RETAIN', ''],
 'gdscript': ['and as assert await break breakpoint class class_name const continue elif else enum extends for func if in is match namespace not or pass preload return self signal static super trait var void when while yield', 'false null true INF NAN PI TAU AABB Array Basis Callable Color Dictionary NodePath Object PackedByteArray PackedColorArray PackedFloat32Array PackedFloat64Array PackedInt32Array PackedInt64Array PackedStringArray PackedVector2Array PackedVector3Array Plane Projection Quaternion RID Rect2 Rect2i Signal String StringName Transform2D Transform3D Variant Vector2 Vector2i Vector3 Vector3i Vector4 Vector4i bool float int'],
 'gui4cli': ['', '', '', '', 'and break call case else elseif endfor endif endselect endwhile for gosub goto if or otherwise quit return select set stop while'],
 'json': ['false null true', '@base @container @context @default @direction @embed @explicit @graph @id @import @included @index @json @language @list @nest @none @omitDefault @prefix @preserve @propagate @protected @requireAll @reverse @set @type @value @version @vocab'],
 'mssql': ['add all alter and any as asc authorization backup begin between break browse bulk by cascade case catch check checkpoint close clustered collate column commit compute constraint contains containstable continue create cross current cursor database dbcc deallocate declare default delete deny desc disk distinct distributed drop dump else end errlvl escape except exec execute exists exit external fetch file fillfactor for foreign freetext freetexttable from full function go goto grant group having holdlock identity identity_insert identitycol if in index inner insert intersect into is join key kill left like lineno load merge national nocheck nonclustered not null of off offsets on open opendatasource openquery openrowset openxml option or order outer output over percent pivot plan primary print proc procedure public raiserror read readtext reconfigure references replication restore restrict return revert revoke right rollback rowcount rowguidcol rule save schema securityaudit select session_user set setuser shutdown some statistics system_user table tablesample textsize then throw to top tran transaction trigger truncate try tsequal union unique unpivot update updatetext use user values varying view waitfor when where while with within writetext', 'bigint binary bit char cursor date datetime datetime2 datetimeoffset decimal float geography geometry hierarchyid image int json money nchar ntext numeric nvarchar real rowversion smalldatetime smallint smallmoney sql_variant sysname table text time timestamp tinyint uniqueidentifier varbinary varchar vector xml', 'all_columns all_objects columns databases foreign_keys index_columns indexes objects partitions schemas sql_modules syscolumns sysindexes sysobjects sysprocesses systypes sysusers tables triggers types views', 'connections cpu_busy cursor_rows datefirst dbts error fetch_status identity idle io_busy langid language lock_timeout max_connections max_precision nestlevel options pack_received pack_sent procid rowcount servername servicename spid textsize timeticks total_errors trancount version', 'abs acos app_name approx_count_distinct ascii asin atan atn2 avg cast ceiling char charindex checksum choose coalesce col_length col_name concat concat_ws convert cos cot count count_big current_timestamp current_user datalength dateadd datediff datediff_big datefromparts datename datepart day db_id db_name degrees dense_rank difference eomonth error_line error_message error_number error_procedure error_severity error_state exp first_value floor format getdate getutcdate grouping hashbytes host_name iif isdate isjson isnull isnumeric json_modify json_query json_value lag last_value lead len log log10 lower ltrim max min month newid newsequentialid ntile nullif object_id object_name parse parsename patindex percent_rank pi power quotename radians rand rank replace replicate reverse round row_number rtrim scope_identity sign sin soundex space sqrt square stdev stdevp str string_agg string_escape string_split stuff substring sum switchoffset sysdatetime sysdatetimeoffset sysutcdatetime tan todatetimeoffset translate trim try_cast try_convert try_parse typeproperty unicode upper user_name var varp year', 'sp_addlinkedserver sp_configure sp_databases sp_depends sp_executesql sp_help sp_helpdb sp_helpindex sp_helptext sp_lock sp_recompile sp_rename sp_spaceused sp_tables sp_who', 'all and any between exists in like not or some'],
 'python': ['False None True and as assert async await break case class continue def del elif else except finally for from global if import in is lambda match nonlocal not or pass raise return try type while with yield', 'ArithmeticError AssertionError AttributeError BaseException Exception FileNotFoundError ImportError IndexError KeyError KeyboardInterrupt NotImplementedError OSError RuntimeError StopIteration TypeError ValueError ZeroDivisionError abs aiter all anext any ascii bin bool breakpoint bytearray bytes callable chr classmethod compile complex delattr dict dir divmod enumerate eval exec filter float format frozenset getattr globals hasattr hash help hex id input int isinstance issubclass iter len list locals map max memoryview min next object oct open ord pow print property range repr reversed round self set setattr slice sorted staticmethod str sum super tuple type vars zip'],
 'sas': ['%do %else %end %eval %global %goto %if %include %let %local %macro %mend %put %return %scan %str %substr %sysevalf %sysfunc %then %to %until %upcase %while', 'contents data datasets export format freq glm import logistic means mixed plot print proc quit rank reg report run sgplot sort sql stdize summary tabulate transpose ttest univariate', 'abs ceil cat cats catx coalesce compress count date datepart day exp find floor index input int intck intnx lag left length log lowcase max mdy mean min missing mod month n nmiss propcase put ranuni round scan sqrt std strip substr sum time today trim upcase year', 'array attrib by cards class datalines delete do drop else end file filename footnote format goto id if infile informat input keep label length libname link merge missing model modify options otherwise output put rename retain return select set stop sum tables tables then title to until update value var weight when where while'],
 'haskell': ['as case class data default deriving do else family forall foreign hiding if import in infix infixl infixr instance let mdo module newtype of pattern proc qualified rec then type where'],
 'toml': ['false inf nan true'], 'yaml': ['false n no null off on true y yes ~'],
 'xml': ['ATTLIST DOCTYPE ELEMENT ENTITY NOTATION'],
}

def scite(folder):
    """The settings in SciTE's .properties files, with their variables filled in."""
    raw = {}
    for f in sorted(glob.glob(str(Path(folder)/'scite/src/*.properties'))):
        text = re.sub(r'\\\r?\n[ \t]*', ' ', Path(f).read_text('latin-1'))
        for line in text.splitlines():
            if '=' in line and not line.startswith('#'):
                k, v = line.strip().split('=', 1); raw[k] = v
    def fill(s, depth=0): return re.sub(r'\$\(([^()]+)\)', lambda m: fill(raw.get(m[1], ''), depth + 1) if depth < 20 else '', s)
    return raw, fill

def main(folder):
    raw, fill = scite(folder); out = []; seen = {}
    for row in TABLE.strip().splitlines():
        name, label, menu, lexer, source, ext, line, block, opt = [p.replace('\\|', '|') for p in re.split(r'(?<!\\)\|', row)]
        lists = []
        if EXTRA.get(name): lists = [' '.join(sorted(set(W(l)))) for l in EXTRA[name]]
        elif source:
            pat = source if source.startswith('*') else f'$(file.patterns.{source})'
            for i in range(1, 10): lists.append(' '.join(dict.fromkeys(W(fill(raw.get(f'keywords{i if i > 1 else ""}.{pat}', ''))))))
            while lists and not lists[-1]: lists.pop()
            if not lists: print('no keywords:', name)
        if name == 'html': lists = [lists[0], lists[5]]   # the lists between are for scripts, which come from their own languages
        if name == 'cpp': lists.append(DOC)
        o = {'name': name, 'label': label, 'lexer': lexer, 'command': int(menu), 'extensions': W(ext)}
        for e in o['extensions']:
            if e in seen: print('twice:', e, name, seen[e])
            seen[e] = name
        if line: o['lineComment'] = line.replace('BACKSLASH', '\\')
        if block: o['blockComment'] = W(block)
        if lists: o['keywords'] = lists
        props = {}
        for p in W(opt):
            k, v = p.split('=', 1)
            if k == 'sub': o['wordStyles'] = [int(x) for x in v.split(',')]
            elif k == 'tab': o['tab'] = int(v.rstrip('s')); o['spaces'] = v.endswith('s')
            elif k == 'words': o['wordCharacters'] = v
            else: props[k] = v
        if props: o['properties'] = props
        out.append(o)
    target = Path(__file__).resolve().parent.parent/'src/Caret/Data/languages.json'
    target.write_text('[\n' + ',\n'.join(json.dumps(o, ensure_ascii=False) for o in out) + '\n]\n', encoding='utf-8')
    print(len(out), 'languages,', sum(len(W(l)) for o in out for l in o.get('keywords', [])), 'keywords')

main(sys.argv[1])
