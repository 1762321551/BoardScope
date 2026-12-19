"""Explicit, isolated C++ rebuild for Windows x64. No changes to user PATH."""
from pathlib import Path
import sys, os, shutil, hashlib, subprocess, tempfile, ctypes
root=Path(__file__).resolve().parent
src=root/'native/copper.cpp'
out=root/'bin/copper.dll'
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def main():
    if os.name!='nt':
        raise SystemExit('Requires Windows x64.')
    # Suppress Windows loader/GP fault dialogs before launching tools or their children.
    # This is scoped to this helper process and children, not the computer or terminal.
    kernel=ctypes.WinDLL('kernel32',use_last_error=True)
    kernel.SetErrorMode(kernel.GetErrorMode() | 0x8003)
    if kernel.GetErrorMode()&0x8003!=0x8003:
        raise SystemExit('Cannot ensure noninteractive compilation.')
    compiler=Path(os.environ.get('BOARDSCOPE_GXX',r'C:\msys64\ucrt64\bin\g++.exe')).resolve()
    if not compiler.is_file():
        raise SystemExit('Install the MSYS2 UCRT64 GCC toolchain or set BOARDSCOPE_GXX to g++.exe.')
    folder=compiler.parent
    # Verify this build's toolchain directory before any process is spawned.
    core=list((folder.parent/'lib/gcc/x86_64-w64-mingw32').glob('*/cc1plus.exe'))
    if not core:raise SystemExit('Missing cc1plus in the selected UCRT64 installation.')
    def imports(path):
        import struct
        raw=path.read_bytes()
        get=lambda fmt,offset:struct.unpack_from('<'+fmt,raw,offset)
        head=get('I',60)[0]; n=get('H',head+6)[0]; opt=head+24; size=get('H',head+20)[0]
        if get('H',head+4)[0]!=0x8664:raise SystemExit(f'Expected x64 tools: {path.name}')
        table=get('I',opt+120)[0]
        if not table:return
        sections=[get('IIII',opt+size+40*i+8) for i in range(n)]
        def off(rva):return next(p+rva-v for vs,v,rs,p in sections if v<=rva<v+max(vs,rs))
        start=off(table)
        while True:
            rva=get('I',start+12)[0]
            if not rva:break
            i=off(rva);yield raw[i:raw.index(b'\0',i)].decode('ascii')
            start+=20
    checked=set()
    def check(path):
        if path in checked:return
        checked.add(path)
        if not path.is_file():raise SystemExit('Missing compiler dependency: '+str(path))
        for dll in imports(path):
            if dll.lower().startswith(('lib','zlib','zstd')):check(folder/dll)
    if len(core)>1:raise SystemExit('Multiple installed GCC versions. Please select a single-version UCRT64 installation.')
    helpers=[core[0],core[0].parent/'collect2.exe',folder/'as.exe',folder/'ld.exe']
    for tool in [compiler,*helpers]:check(tool)
    print('Native preflight OK:',len(checked),'files. Compiler dependencies first on a private PATH.')
    env=os.environ.copy()
    for k in ['GCC_EXEC_PREFIX','COMPILER_PATH','LIBRARY_PATH','CPLUS_INCLUDE_PATH','CPATH','C_INCLUDE_PATH','COLLECT_GCC','LD_LIBRARY_PATH']:
        env.pop(k,None)
    env['PATH']=os.pathsep.join([str(folder),str(Path(env['SYSTEMROOT'])/'System32'),env['SYSTEMROOT']])
    base=Path(env.get('BOARDSCOPE_BUILD_TEMP',str(root/'.tmp')))
    base.mkdir(exist_ok=True,parents=True)
    if not str(base.resolve()).isascii():
        raise SystemExit('For a native rebuild set BOARDSCOPE_BUILD_TEMP to an existing writable ASCII path or use the supplied verified binary.')
    with tempfile.TemporaryDirectory(prefix='cxx-',dir=base) as tmp:
        temp=Path(tmp)
        env.update(TMP=tmp,TEMP=tmp,TMPDIR=tmp)
        shutil.copyfile(src,temp/'copper.cpp')
        for tool in helpers:
            shutil.copyfile(tool,temp/tool.name)
        for path in checked:
            if path.suffix.lower()=='.dll':shutil.copyfile(path,temp/path.name)
        # Use the same-bitness runtime beside each helper, including the assembler and linker.
        opts=[str(compiler),'-B'+temp.as_posix()+'/','-std=c++20','-O3','-DNDEBUG','-shared','-static','-s','-Wl,--no-insert-timestamp','-o','copper.dll','copper.cpp']
        r=subprocess.run(opts,cwd=tmp,env=env,capture_output=True,timeout=120,creationflags=subprocess.CREATE_NO_WINDOW)
        if r.returncode:
            print((r.stdout+r.stderr).decode('utf-8','replace')[-1600:],file=sys.stderr)
            raise SystemExit('Compiler failed, no output replaced. Exit 0x%08x.'%(r.returncode & 0xffffffff))
        lib=temp/'copper.dll'
        deps=list(imports(lib))
        if any(d.lower().startswith(('lib','zlib','zstd')) for d in deps):
            raise SystemExit('Unexpected non-system runtime dependency. See static link options.')
        print('Imports:',', '.join(d for d in deps if not d.startswith('api-ms-')))
        out.parent.mkdir(exist_ok=True)
        with tempfile.NamedTemporaryFile(dir=out.parent,delete=False) as fp:
            stage=Path(fp.name)
            fp.write(lib.read_bytes())
        try:os.replace(stage,out)
        finally:stage.unlink(missing_ok=True)
    print('Static library',sha(out))
if __name__=='__main__':main()
