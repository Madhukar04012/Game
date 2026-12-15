import os, sys, runpy, traceback, ctypes
sys.dont_write_bytecode = True; sys.stdout = sys.stderr = open(os.environ['CARTOOLS_LOG'], 'w', buffering=1, encoding='utf-8'); p = os.environ['CARTOOLS_SCRIPT']; sys.path.insert(0, os.path.dirname(p)); a = os.environ.get('CARTOOLS_ARGS', ''); sys.argv = [p]+(a.split('|') if a else [])
ctypes.windll.kernel32.SetPriorityClass(ctypes.windll.kernel32.GetCurrentProcess(), 0x4000)   # below normal: keep the laptop usable
try: runpy.run_path(p, run_name='__main__'); print('[[OK]]')
except BaseException: traceback.print_exc(); print('[[FAIL]]')
