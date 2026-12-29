"""Writes src/Caret/Data/autoCompletion/*.xml: names to complete and the parameters of functions.

Usage: python tools/completions.py <folder>, where <folder> holds the unpacked npm packages typescript (5.x), mdn-data and
@vscode/web-custom-data as "typescript", "mdn-data" and "web-custom-data". Needs .NET (its reference files), PHP, Go, CMake and
Python. The file format is the one Notepad++ uses, so people can add files of their own. Languages without a file complete
from the keywords in languages.json.

Sources: licenses/Completions.txt. The lists C, CPP, PERL, LUA and RUST were written for Bracepad from the documentation of each language."""
import builtins, glob, html, inspect, json, os, re, subprocess, sys
from pathlib import Path

data = Path(__file__).resolve().parent.parent/'src/Caret/Data'
W = str.split

# name(parameters) result, one function a line; several lines with one name are its forms. A line without brackets holds plain names.
C = '''
abort() void
abs(int n) int
acos(double x) double
aligned_alloc(size_t alignment, size_t size) void*
asctime(const struct tm* time) char*
asin(double x) double
assert(condition) void
atan(double x) double
atan2(double y, double x) double
atexit(void (*handler)(void)) int
atof(const char* text) double
atoi(const char* text) int
atol(const char* text) long
atoll(const char* text) long long
bsearch(const void* key, const void* base, size_t count, size_t size, int (*compare)(const void*, const void*)) void*
calloc(size_t count, size_t size) void*
cbrt(double x) double
ceil(double x) double
clearerr(FILE* stream) void
clock() clock_t
copysign(double magnitude, double sign) double
cos(double angle) double
cosh(double x) double
ctime(const time_t* time) char*
difftime(time_t end, time_t start) double
div(int numerator, int denominator) div_t
exit(int status) void
exp(double x) double
exp2(double x) double
fabs(double x) double
fclose(FILE* stream) int
feof(FILE* stream) int
ferror(FILE* stream) int
fflush(FILE* stream) int
fgetc(FILE* stream) int
fgetpos(FILE* stream, fpos_t* position) int
fgets(char* buffer, int size, FILE* stream) char*
floor(double x) double
fma(double x, double y, double z) double
fmax(double x, double y) double
fmin(double x, double y) double
fmod(double x, double y) double
fopen(const char* path, const char* mode) FILE*
fprintf(FILE* stream, const char* format, ...) int
fputc(int character, FILE* stream) int
fputs(const char* text, FILE* stream) int
fread(void* buffer, size_t size, size_t count, FILE* stream) size_t
free(void* memory) void
freopen(const char* path, const char* mode, FILE* stream) FILE*
frexp(double value, int* exponent) double
fscanf(FILE* stream, const char* format, ...) int
fseek(FILE* stream, long offset, int origin) int
fsetpos(FILE* stream, const fpos_t* position) int
ftell(FILE* stream) long
fwrite(const void* buffer, size_t size, size_t count, FILE* stream) size_t
getc(FILE* stream) int
getchar() int
getenv(const char* name) char*
gmtime(const time_t* time) struct tm*
hypot(double x, double y) double
isalnum(int character) int
isalpha(int character) int
isblank(int character) int
iscntrl(int character) int
isdigit(int character) int
isfinite(x) int
isgraph(int character) int
isinf(x) int
islower(int character) int
isnan(x) int
isprint(int character) int
ispunct(int character) int
isspace(int character) int
isupper(int character) int
isxdigit(int character) int
labs(long n) long
ldexp(double x, int exponent) double
ldiv(long numerator, long denominator) ldiv_t
localtime(const time_t* time) struct tm*
log(double x) double
log10(double x) double
log1p(double x) double
log2(double x) double
longjmp(jmp_buf environment, int status) void
lround(double x) long
malloc(size_t size) void*
memchr(const void* memory, int byte, size_t size) void*
memcmp(const void* left, const void* right, size_t size) int
memcpy(void* target, const void* source, size_t size) void*
memmove(void* target, const void* source, size_t size) void*
memset(void* memory, int byte, size_t size) void*
mktime(struct tm* time) time_t
modf(double x, double* whole) double
nearbyint(double x) double
offsetof(type, member) size_t
perror(const char* message) void
pow(double base, double exponent) double
printf(const char* format, ...) int
putc(int character, FILE* stream) int
putchar(int character) int
puts(const char* text) int
qsort(void* base, size_t count, size_t size, int (*compare)(const void*, const void*)) void
raise(int signal) int
rand() int
realloc(void* memory, size_t size) void*
remainder(double x, double y) double
remove(const char* path) int
rename(const char* from, const char* to) int
rewind(FILE* stream) void
round(double x) double
scanf(const char* format, ...) int
setjmp(jmp_buf environment) int
setlocale(int category, const char* locale) char*
setvbuf(FILE* stream, char* buffer, int mode, size_t size) int
signal(int signal, void (*handler)(int)) void (*)(int)
sin(double angle) double
sinh(double x) double
snprintf(char* buffer, size_t size, const char* format, ...) int
sprintf(char* buffer, const char* format, ...) int
sqrt(double x) double
srand(unsigned int seed) void
sscanf(const char* text, const char* format, ...) int
strcat(char* target, const char* source) char*
strchr(const char* text, int character) char*
strcmp(const char* left, const char* right) int
strcoll(const char* left, const char* right) int
strcpy(char* target, const char* source) char*
strcspn(const char* text, const char* reject) size_t
strdup(const char* text) char*
strerror(int error) char*
strftime(char* buffer, size_t size, const char* format, const struct tm* time) size_t
strlen(const char* text) size_t
strncat(char* target, const char* source, size_t count) char*
strncmp(const char* left, const char* right, size_t count) int
strncpy(char* target, const char* source, size_t count) char*
strpbrk(const char* text, const char* accept) char*
strrchr(const char* text, int character) char*
strspn(const char* text, const char* accept) size_t
strstr(const char* text, const char* part) char*
strtod(const char* text, char** end) double
strtof(const char* text, char** end) float
strtok(char* text, const char* delimiters) char*
strtol(const char* text, char** end, int base) long
strtoll(const char* text, char** end, int base) long long
strtoul(const char* text, char** end, int base) unsigned long
strtoull(const char* text, char** end, int base) unsigned long long
system(const char* command) int
tan(double angle) double
tanh(double x) double
time(time_t* result) time_t
tmpfile() FILE*
tolower(int character) int
toupper(int character) int
trunc(double x) double
ungetc(int character, FILE* stream) int
va_arg(va_list arguments, type) type
va_copy(va_list target, va_list source) void
va_end(va_list arguments) void
va_start(va_list arguments, last) void
vfprintf(FILE* stream, const char* format, va_list arguments) int
vprintf(const char* format, va_list arguments) int
vsnprintf(char* buffer, size_t size, const char* format, va_list arguments) int
wcscmp(const wchar_t* left, const wchar_t* right) int
wcscpy(wchar_t* target, const wchar_t* source) wchar_t*
wcslen(const wchar_t* text) size_t
EOF NULL RAND_MAX EXIT_SUCCESS EXIT_FAILURE BUFSIZ SEEK_SET SEEK_CUR SEEK_END stdin stdout stderr errno INT_MAX INT_MIN UINT_MAX LONG_MAX LONG_MIN CHAR_BIT SIZE_MAX DBL_MAX DBL_MIN DBL_EPSILON FLT_MAX FLT_MIN FLT_EPSILON clock_t time_t fpos_t va_list jmp_buf div_t __FILE__ __LINE__ __DATE__ __TIME__ __func__
#define #elif #else #endif #error #if #ifdef #ifndef #include #line #pragma #undef
'''
CPP = '''
accumulate(first, last, init) T
accumulate(first, last, init, operation) T
all_of(first, last, predicate) bool
any_of(first, last, predicate) bool
binary_search(first, last, value) bool
binary_search(first, last, value, compare) bool
clamp(value, low, high) const T&
copy(first, last, output) OutputIt
copy_if(first, last, output, predicate) OutputIt
count(first, last, value) difference_type
count_if(first, last, predicate) difference_type
distance(first, last) difference_type
emplace_back(arguments...) reference
equal(first1, last1, first2) bool
fill(first, last, value) void
find(first, last, value) InputIt
find_if(first, last, predicate) InputIt
for_each(first, last, function) UnaryFunction
format(format_string, arguments...) std::string
forward(value) T&&
from_chars(first, last, value) from_chars_result
generate(first, last, generator) void
get(tuple) T&
getline(input, text) istream&
getline(input, text, delimiter) istream&
iota(first, last, value) void
is_sorted(first, last) bool
lower_bound(first, last, value) ForwardIt
make_pair(first, second) pair<T1, T2>
make_shared(arguments...) shared_ptr<T>
make_tuple(arguments...) tuple<T...>
make_unique(arguments...) unique_ptr<T>
max(a, b) const T&
max_element(first, last) ForwardIt
merge(first1, last1, first2, last2, output) OutputIt
min(a, b) const T&
min_element(first, last) ForwardIt
move(value) remove_reference_t<T>&&
next(iterator, n = 1) InputIt
none_of(first, last, predicate) bool
partition(first, last, predicate) ForwardIt
prev(iterator, n = 1) BidirIt
print(format_string, arguments...) void
println(format_string, arguments...) void
push_back(value) void
remove_if(first, last, predicate) ForwardIt
replace(first, last, old_value, new_value) void
reserve(capacity) void
resize(count) void
resize(count, value) void
reverse(first, last) void
rotate(first, middle, last) ForwardIt
shuffle(first, last, generator) void
sort(first, last) void
sort(first, last, compare) void
stable_sort(first, last) void
stable_sort(first, last, compare) void
static_pointer_cast(pointer) shared_ptr<T>
stod(text, position = nullptr) double
stoi(text, position = nullptr, base = 10) int
stol(text, position = nullptr, base = 10) long
substr(position = 0, count = npos) basic_string
swap(a, b) void
to_string(value) std::string
transform(first, last, output, operation) OutputIt
transform(first1, last1, first2, output, operation) OutputIt
unique(first, last) ForwardIt
upper_bound(first, last, value) ForwardIt
std string string_view wstring vector array deque list forward_list map multimap unordered_map set multiset unordered_set stack queue priority_queue span bitset pair tuple optional variant any expected function reference_wrapper unique_ptr shared_ptr weak_ptr cout cin cerr clog endl flush ostream istream iostream fstream ifstream ofstream stringstream istringstream ostringstream filesystem path thread jthread mutex shared_mutex recursive_mutex lock_guard unique_lock scoped_lock condition_variable atomic future promise async chrono duration time_point steady_clock system_clock regex regex_match regex_search regex_replace exception runtime_error logic_error invalid_argument out_of_range bad_alloc numeric_limits initializer_list iterator const_iterator size_type value_type npos begin end cbegin cend rbegin rend empty size length capacity clear insert erase emplace front back at data c_str append compare contains starts_with ends_with pop_back push pop top ranges views nullopt monostate visit get_if holds_alternative complex ratio random_device mt19937 uniform_int_distribution uniform_real_distribution normal_distribution enable_shared_from_this enable_if_t is_same_v decay_t conditional_t true_type false_type
'''
PERL = '''
abs(number)
abs()
atan2(y, x)
bind(socket, name)
binmode(handle, layer)
binmode(handle)
bless(reference, class)
bless(reference)
chdir(directory)
chmod(mode, files...)
chomp(variable)
chomp()
chop(variable)
chop()
chown(uid, gid, files...)
chr(number)
close(handle)
closedir(handle)
connect(socket, name)
cos(number)
crypt(text, salt)
defined(expression)
delete(element)
die(list...)
do(file)
each(hash)
eof(handle)
eof()
eval(expression)
exec(command, arguments...)
exists(element)
exit(status)
exp(number)
fc(text)
fileno(handle)
flock(handle, operation)
fork()
getc(handle)
gmtime(time)
grep(expression, list...)
hex(text)
index(text, part, position)
index(text, part)
int(number)
ioctl(handle, function, value)
join(separator, list...)
keys(hash)
kill(signal, processes...)
lc(text)
lcfirst(text)
length(text)
link(old, new)
localtime(time)
localtime()
log(number)
lstat(file)
map(expression, list...)
mkdir(directory, mode)
mkdir(directory)
oct(text)
open(handle, mode, path)
open(handle, path)
opendir(handle, directory)
ord(character)
pack(template, list...)
pipe(reader, writer)
pop(array)
pos(variable)
print(handle, list...)
print(list...)
printf(handle, format, list...)
printf(format, list...)
push(array, list...)
quotemeta(text)
rand(limit)
rand()
read(handle, buffer, length, offset)
read(handle, buffer, length)
readdir(handle)
readline(handle)
readlink(file)
ref(value)
rename(old, new)
require(file)
reverse(list...)
rewinddir(handle)
rindex(text, part, position)
rindex(text, part)
rmdir(directory)
say(handle, list...)
say(list...)
scalar(expression)
seek(handle, position, origin)
select(handle)
select(read, write, error, timeout)
shift(array)
shift()
sin(number)
sleep(seconds)
socket(handle, domain, type, protocol)
sort(compare, list...)
sort(list...)
splice(array, offset, length, list...)
splice(array, offset, length)
splice(array, offset)
split(pattern, text, limit)
split(pattern, text)
sprintf(format, list...)
sqrt(number)
srand(seed)
stat(file)
substr(text, offset, length, replacement)
substr(text, offset, length)
substr(text, offset)
symlink(old, new)
sysopen(handle, path, flags, permissions)
sysread(handle, buffer, length, offset)
system(command, arguments...)
syswrite(handle, buffer, length, offset)
tell(handle)
tie(variable, class, list...)
time()
truncate(handle, length)
uc(text)
ucfirst(text)
umask(mask)
undef(variable)
unlink(files...)
unpack(template, text)
unshift(array, list...)
untie(variable)
utime(access, change, files...)
values(hash)
vec(text, offset, bits)
wait()
waitpid(process, flags)
wantarray()
warn(list...)
and cmp continue else elsif eq for foreach ge given goto gt if last le local lt my ne next no not or our package redo return state sub unless until use when while x xor BEGIN END STDERR STDIN STDOUT __DATA__ __END__ __FILE__ __LINE__ __PACKAGE__ strict warnings utf8 feature constant parent base lib vars
'''
LUA = '''
assert(value, message) any
collectgarbage(option, argument) any
dofile(file) any
error(message, level)
getmetatable(object) table
ipairs(table) function
load(chunk, name, mode, environment) function
loadfile(file, mode, environment) function
next(table, index) any
pairs(table) function
pcall(function, ...) boolean
print(...)
rawequal(a, b) boolean
rawget(table, index) any
rawlen(value) integer
rawset(table, index, value) table
require(name) any
select(index, ...) any
setmetatable(table, metatable) table
tonumber(value, base) number
tostring(value) string
type(value) string
warn(message, ...)
xpcall(function, handler, ...) boolean
byte(text, first, last) integer
char(...) string
concat(table, separator, first, last) string
find(text, pattern, start, plain) integer
format(format, ...) string
gmatch(text, pattern, start) function
gsub(text, pattern, replacement, count) string
insert(table, value)
insert(table, position, value)
len(text) integer
lower(text) string
match(text, pattern, start) string
move(from, first, last, position, to) table
pack(...) table
packsize(format) integer
remove(table, position) any
rep(text, count, separator) string
reverse(text) string
sort(table, compare)
sub(text, first, last) string
unpack(list, first, last) any
upper(text) string
abs(x) number
acos(x) number
asin(x) number
atan(y, x) number
ceil(x) integer
cos(x) number
deg(x) number
exp(x) number
floor(x) integer
fmod(x, y) number
log(x, base) number
max(x, ...) number
min(x, ...) number
modf(x) integer
rad(x) number
random(first, last) number
randomseed(seed)
sin(x) number
sqrt(x) number
tan(x) number
tointeger(x) integer
clock() number
date(format, time) string
difftime(later, earlier) number
execute(command) boolean
exit(code, close)
getenv(name) string
rename(old, new) boolean
setlocale(locale, category) string
time(table) integer
tmpname() string
close(file) boolean
input(file) file
lines(file, ...) function
open(file, mode) file
output(file) file
popen(program, mode) file
read(...) any
write(...) file
seek(origin, offset) integer
flush() file
create(function) thread
resume(thread, ...) boolean
running() thread
status(thread) string
wrap(function) function
yield(...) any
codepoint(text, first, last) integer
offset(text, count, start) integer
codes(text) function
and break coroutine debug do else elseif end false for function goto if in io local math nil not or os package pi huge maxinteger mininteger path loaded preload repeat return string table then true until utf8 while self _G _ENV _VERSION __index __newindex __call __tostring __len __eq __lt __le __add __sub __mul __div __mod __pow __unm __concat __gc __close __mode __name __pairs
'''
RUST = '''
assert!(condition, message...)
assert_eq!(left, right, message...)
assert_ne!(left, right, message...)
dbg!(value) T
debug_assert!(condition, message...)
eprintln!(format, arguments...)
format!(format, arguments...) String
panic!(format, arguments...) !
print!(format, arguments...)
println!(format, arguments...)
todo!(format, arguments...) !
unimplemented!(format, arguments...) !
unreachable!(format, arguments...) !
vec!(elements...) Vec<T>
write!(target, format, arguments...) Result
writeln!(target, format, arguments...) Result
and_then(function) Option<U>
as_bytes() &[u8]
as_ref() &T
as_str() &str
chars() Chars
clone() Self
cloned() Option<T>
collect() B
contains(value) bool
contains_key(key) bool
enumerate() Enumerate
expect(message) T
extend(iterator)
filter(predicate) Filter
filter_map(function) FilterMap
find(predicate) Option<T>
flat_map(function) FlatMap
fold(initial, function) B
get(index) Option<&T>
get_mut(index) Option<&mut T>
insert(index, element)
into_iter() IntoIter
is_empty() bool
is_err() bool
is_none() bool
is_ok() bool
is_some() bool
iter() Iter
iter_mut() IterMut
join(separator) String
len() usize
map(function) Map
map_err(function) Result<T, F>
ok_or(error) Result<T, E>
parse() Result<F, F::Err>
pop() Option<T>
push(value)
push_str(text)
remove(index) T
replace(from, to) String
retain(predicate)
rev() Rev
skip(count) Skip
sort()
sort_by(compare)
sort_by_key(key)
split(pattern) Split
split_whitespace() SplitWhitespace
starts_with(pattern) bool
ends_with(pattern) bool
sum() S
take(count) Take
to_owned() T
to_string() String
to_vec() Vec<T>
trim() &str
unwrap() T
unwrap_or(default) T
unwrap_or_default() T
unwrap_or_else(function) T
with_capacity(capacity) Self
zip(iterator) Zip
as async await break const continue crate dyn else enum extern false fn for if impl in let loop match mod move mut pub ref return self Self static struct super trait true type unsafe use where while bool char f32 f64 i8 i16 i32 i64 i128 isize str u8 u16 u32 u64 u128 usize Arc BTreeMap BTreeSet BinaryHeap Box Cell Clone Copy Cow Debug Default Deref Display Drop Duration Eq Err Error File From FromStr Future Hash HashMap HashSet Instant Into Iterator Mutex None Ok Option Ord PartialEq PartialOrd Path PathBuf Pin Rc RefCell Result RwLock Send Sized Some String Sync ToString TryFrom TryInto Vec VecDeque Weak
'''

def hand(text):
    out = {}
    for line in text.strip().splitlines():
        m = re.fullmatch(r'([\w!]+)\((.*)\)(?: ([^()]*(?:\(\*\)\(int\))?))?', line) if '(' in line else None
        if m: out.setdefault(m[1], []).append((m[3] or '', cut(m[2]), ''))
        else:
            assert '(' not in line, line
            for w in W(line): out.setdefault(w, [])
    return out
def cut(t):
    """Splits a parameter list at the commas outside brackets."""
    r, depth, s = [], 0, ''
    for i, c in enumerate(t):
        if c in '([{<': depth += 1
        elif c in ')]}' or c == '>' and t[i - 1] != '=': depth -= 1
        if c == ',' and depth == 0: r.append(s.strip()); s = ''
        else: s += c
    return r + [s.strip()] if s.strip() else r
def write(name, words, ignore_case=False, extra=''):
    esc = lambda s: html.escape(re.sub(r'\s+', ' ', s), quote=True); L = ['<?xml version="1.0" encoding="UTF-8"?>', '<NotepadPlus>', ' <AutoComplete>', f'  <Environment ignoreCase="{"yes" if ignore_case else "no"}" startFunc="(" stopFunc=")" paramSeparator="," terminal=";"{extra}/>']
    for n in sorted(words, key=lambda w: (w.lower(), w)):
        forms = list(dict.fromkeys((r, tuple(p), d) for r, p, d in words[n]))[:12]
        if not forms: L.append(f'  <KeyWord name="{esc(n)}"/>'); continue
        L.append(f'  <KeyWord name="{esc(n)}" func="yes">')
        for r, p, d in forms:
            L.append(f'   <Overload retVal="{esc(r)}"' + (f' descr="{esc(d)}"' if d else '') + ('/>' if not p else '>' + ''.join(f'<Param name="{esc(x)}"/>' for x in p) + '</Overload>'))
        L.append('  </KeyWord>')
    (data/'autoCompletion').mkdir(exist_ok=True); (data/f'autoCompletion/{name}.xml').write_text('\n'.join(L + [' </AutoComplete>', '</NotepadPlus>', '']), encoding='utf-8'); print(name, len(words), 'names')

languages = {l['name']: l for l in json.loads((data/'languages.json').read_text('utf-8'))}
def keywords(name, *lists): return {w: [] for i in lists or range(len(languages[name]['keywords'])) for w in W(languages[name]['keywords'][i])}

def python():
    out = keywords('python')
    def add(n, o):
        try: s = inspect.signature(o); out[n] = [('', [str(p.replace(annotation=inspect.Parameter.empty)) for k, p in s.parameters.items() if k not in ('self', 'cls') and p.kind is not p.VAR_KEYWORD or k == 'kwargs'], '')]
        except (ValueError, TypeError): out.setdefault(n, [])
    for n, o in vars(builtins).items():
        if n[0] != '_' and n not in ('copyright', 'credits', 'license', 'exit', 'quit'): add(n, o) if callable(o) and not (isinstance(o, type) and issubclass(o, BaseException)) else out.setdefault(n, [])
    for n, f in {'range': ['stop', 'start, stop, step=1'], 'dict': ['**kwargs', 'mapping', 'iterable'], 'min': ['iterable, *, key=None, default', 'a, b, *rest, key=None'], 'max': ['iterable, *, key=None, default', 'a, b, *rest, key=None'], 'iter': ['iterable', 'callable, sentinel'], 'next': ['iterator, default'], 'getattr': ['object, name, default'], 'str': ["object=''", "bytes, encoding='utf-8', errors='strict'"], 'int': ['x=0', 'text, base=10'], 'bytes': ['source', 'text, encoding'], 'slice': ['stop', 'start, stop, step=None'], 'type': ['object', 'name, bases, namespace'], 'vars': ['object'], 'dir': ['object'], 'zip': ['*iterables, strict=False'], 'map': ['function, *iterables'], 'filter': ['function, iterable'], 'super': ['', 'type, object']}.items(): out[n] = [('', cut(p), '') for p in f]
    for t in (str, bytes, list, dict, set, tuple, int, float):
        for n, o in vars(t).items():
            if n[0] != '_' and callable(getattr(t, n)) and n not in out: add(n, getattr(t, n))
    for n in dir(object) + dir(int) + '__all__ __call__ __contains__ __delitem__ __dict__ __enter__ __exit__ __file__ __getitem__ __iter__ __len__ __main__ __name__ __next__ __post_init__ __setitem__ __slots__'.split():
        if n.startswith('__'): out.setdefault(n, [])
    for n in sys.stdlib_module_names:
        if n[0] != '_' and n not in ('antigravity', 'this', 'idlelib', 'lib2to3', 'turtledemo'): out.setdefault(n, [])
    write('python', out)

def php():
    code = r'''$skip=['igbinary','redis','Zend OPcache','FFI','readline','xsl','ftp','shmop','sysvmsg','sysvsem','sysvshm']; $o=['f'=>[],'c'=>[]];
    foreach (get_defined_functions()['internal'] as $n) { $f=new ReflectionFunction($n); if ($f->isDeprecated()||in_array($f->getExtensionName(),$skip)) continue; $p=[]; foreach ($f->getParameters() as $a) $p[]=trim(($a->getType()??'').' '.($a->isPassedByReference()?'&':'').($a->isVariadic()?'...':'').'$'.$a->getName()).($a->isOptional()&&!$a->isVariadic()?' = '.($a->isDefaultValueAvailable()?($a->isDefaultValueConstant()?$a->getDefaultValueConstantName():json_encode($a->getDefaultValue())):'?'):''); $o['f'][$n]=[(string)($f->getReturnType()??$f->getTentativeReturnType()??''),$p]; }
    foreach (array_merge(get_declared_classes(),get_declared_interfaces()) as $c) if (!in_array((new ReflectionClass($c))->getExtensionName(),$skip)) $o['c'][]=$c; echo json_encode($o);'''
    d = json.loads(subprocess.run(['php', '-d', 'display_errors=0', '-r', code], capture_output=True, text=True, check=True).stdout); out = keywords('php')
    for c in d['c']:
        if '\\' not in c and '@' not in c: out.setdefault(c, [])
    for n, (r, p) in d['f'].items():
        if '\\' not in n: out[n] = [(r, p, '')]
    for n in W('$_COOKIE $_ENV $_FILES $_GET $_POST $_REQUEST $_SERVER $_SESSION $GLOBALS $this PHP_EOL PHP_INT_MAX PHP_OS_FAMILY PHP_VERSION DIRECTORY_SEPARATOR E_ALL ENT_QUOTES JSON_PRETTY_PRINT JSON_THROW_ON_ERROR __construct __destruct __get __set __isset __unset __call __callStatic __toString __invoke __clone'): out.setdefault(n, [])
    write('php', out, True)

def javascript(folder):
    text = '\n'.join(Path(f).read_text('utf-8') for f in sorted(glob.glob(f'{folder}/typescript/package/lib/lib.es*.d.ts')) + [f'{folder}/typescript/package/lib/lib.dom.d.ts']); text = re.sub(r'/\*.*?\*/|//[^\n]*', '', text, flags=re.S)
    es = '\n'.join(Path(f).read_text('utf-8') for f in sorted(glob.glob(f'{folder}/typescript/package/lib/lib.es*.d.ts'))); es = re.sub(r'/\*.*?\*/|//[^\n]*', '', es, flags=re.S); out = {}
    # From the browser part: what sits directly on window, document and elements.
    dom = 'Window WindowOrWorkerGlobalScope GlobalEventHandlers Document Element HTMLElement Node ParentNode ChildNode EventTarget Event Storage Location History Console Response Body Request Headers URL URLSearchParams FormData DOMTokenList CSSStyleDeclaration HTMLInputElement CanvasRenderingContext2D XMLHttpRequest AbortController'.split()
    chunk = '\n'.join(m[2] for m in re.finditer(r'^interface (\w+)[^{\n]*\{\n(.*?)^\}', text, re.M | re.S) if m[1] in dom)
    def scan(t):
        for m in re.finditer(r'^\s*(?:declare function )?(\w+)\??(?:<[^(\n]*>)?\(([^\n]*)\): ([^\n;]+);', t, re.M):
            if m[1] in ('new', 'constructor'): continue
            p = [re.sub(r'^this: .*', '', x) for x in cut(m[2])]; p = [x for x in p if x]
            if len(', '.join(p)) < 220: out.setdefault(m[1], []).append((m[3] if len(m[3]) < 60 else '', p, ''))
        for m in re.finditer(r'^\s*(?:readonly )?(\w+)\??: ', t, re.M): out.setdefault(m[1], [])
        for m in re.finditer(r'^\s*(?:declare )?(?:var|const|let|interface|class|function) (\w+)', t, re.M): out.setdefault(m[1], [])
    body = lambda t: re.sub(r'\{[^{}\n]*\}', '{…}', t)
    scan(body(es)); scan(body(chunk))
    for m in re.finditer(r'^declare (?:function|var) (\w+)', text, re.M):
        if m[1] not in ('name', 'length', 'top', 'self', 'parent') and not re.match(r'on[a-z]+$', m[1]): out.setdefault(m[1], [])
    out = {k: v for k, v in out.items() if not re.match(r'^(WEBGL|EXT_|OES_|ANGLE|KHR|OVR|WEBKIT|\d)', k) and len(k) > 1 and k not in ('T', 'U')}
    write('javascript', {**out, **{w: out.get(w, []) for w in keywords('javascript.js')}}); write('typescript', {**out, **{w: out.get(w, []) for w in keywords('typescript')}})

def css(folder):
    root = Path(folder)/'mdn-data/package/css'; j = lambda f: json.loads((root/f).read_text('utf-8')); out = {}
    ok = lambda d: d.get('status') not in ('obsolete', 'nonstandard')
    for n, d in j('properties.json').items():
        if ok(d) and n not in ('--*',): out[n] = []
        for w in re.findall(r"(?<![<\w-])([a-z][a-z-]{2,})(?![\w>(-])", re.sub(r"<[^>]*>|'[^']*'", ' ', d['syntax'])) if ok(d) else (): out.setdefault(w, [])
    for n, d in j('functions.json').items():
        if not ok(d): continue
        forms = re.split(r'\)\s*\|\s*(?=[\w-]+\()', re.sub(r'\s+', ' ', d['syntax']).strip()); out[n.rstrip('()')] = [('', [p for p in cut(f.partition('(')[2].removesuffix(')').strip()) if p], '') for f in forms if len(f) < 200] or [('', [], '')]
    for n, d in j('at-rules.json').items():
        if ok(d): out[n] = []
    for n, d in j('selectors.json').items():
        if ok(d) and n.startswith(':'): out[n.rstrip('()')] = []
    write('css', out, True, ' additionalWordChar="-@:"')

def web(folder):
    d = json.loads((Path(folder)/'web-custom-data/package/data/browsers.html-data.json').read_text('utf-8')); out = {t['name']: [] for t in d['tags']}
    for a in [*d['globalAttributes'], *(a for t in d['tags'] for a in t['attributes'])]: out.setdefault(a['name'], [])
    for s in d['valueSets']:
        for v in s['values']:
            if re.fullmatch(r'[a-z][a-z-]{3,}', v['name']): out.setdefault(v['name'], [])
    write('html', out, True, ' additionalWordChar="-"')

def cs():
    root = sorted(glob.glob(os.path.join(os.path.dirname(os.path.realpath(subprocess.run(['which', 'dotnet'], capture_output=True, text=True).stdout.strip())), 'packs/Microsoft.NETCore.App.Ref/*/ref/*')))[-1]; out = keywords('cs')
    spaces = 'System System.IO System.Text System.Linq System.Collections.Generic System.Collections.Concurrent System.Threading System.Threading.Tasks System.Text.RegularExpressions System.Text.Json System.Globalization System.Diagnostics System.Net.Http'.split()
    calls = 'Console Math String Convert File Directory Path Enumerable Task Regex Array DateTime TimeSpan Guid Environment StringBuilder List`1 Dictionary`2 HashSet`1 Queue`1 Stack`1 JsonSerializer Interlocked Thread Random Object Activator GC Stream StreamReader StreamWriter TextWriter TextReader HttpClient Process Debug Char Encoding'.split()
    KEY = {'System.' + k: v for k, v in dict(Int32='int', String='string', Boolean='bool', Char='char', Double='double', Object='object', Int64='long', Byte='byte', Single='float', Decimal='decimal', UInt32='uint', UInt64='ulong', Int16='short', UInt16='ushort', SByte='sbyte').items()}
    for f in glob.glob(root + '/*.xml'):
        for m in re.finditer(r'<member name="([TM]):([^"(]+)(?:\(([^"]*)\))?[^"]*">(.*?)</member>', Path(f).read_text('utf-8'), re.S):
            kind, name, args, doc = m.groups(); owner, _, last = name.rpartition('.')
            if kind == 'T' and owner in spaces: out.setdefault(re.sub(r'`\d+', '', last), [])
            elif kind == 'M' and owner.rpartition('.')[0] in spaces and owner.rpartition('.')[2] in calls and last[0] not in '#o' and 'op_' not in last:
                names = re.findall(r'<param name="(\w+)"', doc); types = cut((args or '').replace('{', '<').replace('}', '>'))
                def short(t):
                    t = re.sub(r'[\w.]+', lambda x: KEY.get(x[0], x[0].rpartition('.')[2]), t.replace('@', '')); return re.sub(r'`+(\d+)', lambda x: 'T' + (str(int(x[1]) + 1) if x[1] != '0' else ''), t)
                if len(types) == len(names): out.setdefault(re.sub(r'`+\d+', '', last), []).append(('', [f'{short(t)} {n}' for t, n in zip(types, names)], ''))
    write('cs', out)

def go():
    out = keywords('go'); root = subprocess.run(['go', 'env', 'GOROOT'], capture_output=True, text=True).stdout.strip(); names = 'bufio bytes context errors fmt io math os slices maps sort strconv strings sync time'.split() + ['net/http', 'encoding/json', 'path/filepath', 'regexp', 'log']
    for f in glob.glob(root + '/api/go1*.txt'):
        for line in open(f, encoding='utf-8'):
            m = re.match(r'pkg ([\w/]+)(?: \([^)]*\))?, (func|method|type|const|var) (?:\((\*?\w+)[^)]*\) )?(\w+)(.*)', line)
            if not m or m[1] not in names or 'deprecated' in line: continue
            if m[2] in ('func', 'method'):
                sig = re.sub(r'^\[.*?\]', '', m[5]); depth = 0; end = 0
                for i, c in enumerate(sig):
                    depth += (c == '(') - (c == ')')
                    if depth == 0: end = i; break
                out.setdefault(m[4], []).append((sig[end + 1:].split('#')[0].strip(), cut(sig[1:end]), f'{m[1]}' + (f', {m[3]}' if m[3] else '')))
            else: out.setdefault(m[4], [])
    for n in names: out.setdefault(n.split('/')[-1], [])
    for n, p, r in [('append', 'slice []T, elements ...T', '[]T'), ('cap', 'v T', 'int'), ('clear', 'v map or slice', ''), ('close', 'c chan<- T', ''), ('copy', 'target, source []T', 'int'), ('delete', 'm map[K]V, key K', ''), ('len', 'v T', 'int'), ('make', 'type, size ...int', 'T'), ('max', 'x T, y ...T', 'T'), ('min', 'x T, y ...T', 'T'), ('new', 'type', '*T'), ('panic', 'v any', ''), ('recover', '', 'any')]: out[n] = [(r, cut(p), 'built in')]
    write('go', out)

def java():
    out = keywords('java'); listing = subprocess.run(['jimage', 'list', '--include', 'regex:/java.base/java/.*', subprocess.run(['java', '-XshowSettings:properties', '-version'], capture_output=True, text=True).stderr.split('java.home = ')[1].split('\n')[0] + '/lib/modules'], capture_output=True, text=True).stdout
    pkg = ''; want = 'java.lang java.util java.io java.time java.nio.file java.util.function java.util.stream java.util.concurrent java.util.regex java.math java.text java.net java.lang.annotation java.nio.charset java.util.concurrent.atomic java.time.format'.split()
    for line in listing.splitlines():
        if m := re.match(r'\s*Package: (\S+)', line): pkg = m[1]
        elif pkg in want and (m := re.fullmatch(r'\s*([A-Z]\w+)', line)): out.setdefault(m[1], [])
    # Methods with the parameter types that the class files give.
    classes = [f'java.lang.{c}' for c in W('Object String StringBuilder Math System Integer Double Long Character Thread Iterable')] + [f'java.util.{c}' for c in W('List Map Set Collection Collections Arrays Objects Optional Iterator Scanner')] + ['java.util.stream.Stream', 'java.util.stream.Collectors', 'java.nio.file.Files', 'java.nio.file.Path', 'java.io.PrintStream']
    for m in re.finditer(r'^  public ((?:(?:static|final|abstract|default|native|synchronized|strictfp) )*)(<.*?> )?(\S.*?) (\w+)\((.*?)\)', subprocess.run(['javap', '-public', *classes], capture_output=True, text=True).stdout, re.M):
        s = lambda t: re.sub(r'\b[a-z]\w*(?:\.[a-z]\w*)*\.(?=[A-Z])', '', t); out.setdefault(m[4], []).append((s(m[3]), cut(s(m[5])), ''))
    write('java', out)

def cmake():
    L = lambda k: subprocess.run(['cmake', f'--help-{k}-list'], capture_output=True, text=True).stdout.split('\n'); out = {w: [] for k in ('command', 'module', 'property', 'variable') for w in L(k) if re.fullmatch(r'\w+', w) and (k != 'variable' or not re.search(r'^(CMAKE_VS_|CPACK_|CTEST_)', w))}
    write('cmake', out, True)

def main(folder):
    c = {**{w: [] for w in keywords('c')}, **hand(C)}; write('c', c); write('cpp', {**{w: [] for w in keywords('cpp', 0, 1)}, **hand(C), **hand(CPP)})
    write('perl', hand(PERL)); write('lua', hand(LUA)); write('rust', hand(RUST), extra=' additionalWordChar="!"')
    python(); php(); javascript(folder); css(folder); web(folder); cs(); go(); java(); cmake()

main(sys.argv[1])
