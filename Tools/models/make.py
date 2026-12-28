import sys, importlib, time, multiprocessing as mp, pickle, os
HERE = '/home/claude/pmodels'
sys.path[:] = [HERE] + [p for p in sys.path if '/bpy/' not in p]
def work(n):
    m = importlib.import_module('park'); t = time.time()
    try: d = m.M[n]()
    except Exception:
        import traceback; return (n, None, traceback.format_exc()[-1500:])
    return (n, d, time.time() - t)
if __name__ == '__main__':
    import kit, park
    want = sys.argv[1:]; cache = HERE + '/cache.pkl'
    C = pickle.load(open(cache, 'rb')) if os.path.exists(cache) else {}
    jobs = [n for n in park.M if want == ['all'] or n in want or n not in C]
    with mp.get_context('spawn').Pool(2) as p:
        for n, d, t in p.imap_unordered(work, jobs):
            if d is None: print('FAIL', n, t); continue
            C[n] = d; print('ok', n, len(d['T']), 'tris', round(t, 1), 's', flush=True)
    C = {k: v for k, v in C.items() if k in park.M}
    pickle.dump(C, open(cache, 'wb'))
    out = HERE + '/ParkModels.bytes'; kit.pack([C[k] for k in C], out)
    print(len(C), 'models', sum(len(d['T']) for d in C.values()), 'tris', os.path.getsize(out) // 1024, 'KB')
