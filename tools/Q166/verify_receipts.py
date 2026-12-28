"""Exact prior final receipt comparison, including Q165 complete recovery."""
import hashlib,json,pathlib,re,sys
ROUTES=("q165","q164","q163","q160","q159","q158","q157","q156","q155","q154","q153-expanded","q153-base","q147","default")
def last(path,route):
    raw=path.read_bytes().splitlines()
    assert raw,path
    value=raw[-1]
    if route=="default":assert re.fullmatch(rb"1920 legacy steps/restores [A-F0-9]{64}",value),path
    else:json.loads(value)
    return value
def main(baseline,candidate):
    rows=[]
    for route in ROUTES:
        a,b=last(baseline/(route+".log"),route),last(candidate/(route+".log"),route)
        assert a==b,route
        rows.append({"route":route,"matched":True,"sha256":hashlib.sha256(b).hexdigest()})
    print(json.dumps(rows,indent=2))
if __name__=="__main__":main(pathlib.Path(sys.argv[1]),pathlib.Path(sys.argv[2]))
