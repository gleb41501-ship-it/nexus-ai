"""Restricted calculator checker. Never execute the submitted source directly."""
import ast, math, json, base64

def require(ok, message):
    if not ok:
        raise ValueError(message)

def check(source, extra):
    require(len(source) <= 6000, "source too long")
    tree = ast.parse(source)
    require(sum(1 for _ in ast.walk(tree)) <= 220, "too complex")
    names = {"percent": 2, "sqrt": 1, "solve": 2}
    if tree.body and isinstance(tree.body[0], ast.Import):
        require(ast.unparse(tree.body.pop(0)) == "import math", "only import math")
    require(len(tree.body)==3, "need three functions percent, sqrt, solve")
    for f in tree.body:
        require(type(f) is ast.FunctionDef and f.name in names, "expected plain functions")
        a=f.args
        require(not (f.decorator_list or f.returns or getattr(f,'type_params',[]) or a.defaults or a.kwonlyargs or a.posonlyargs or a.vararg or a.kwarg), "plain signatures only")
        args={v.arg for v in a.args}
        require(len(args)==len(a.args)==names.pop(f.name) and not args & {'math','ValueError'}, "wrong arguments")
        for n in ast.walk(f):
            require(type(n) in (ast.FunctionDef,ast.arguments,ast.arg,ast.Return,ast.If,ast.IfExp,ast.Compare,ast.Eq,ast.NotEq,ast.Lt,ast.LtE,ast.Gt,ast.GtE,ast.UnaryOp,ast.USub,ast.UAdd,ast.BinOp,ast.Add,ast.Sub,ast.Mult,ast.Div,ast.Name,ast.Load,ast.Constant,ast.Call,ast.Attribute,ast.Raise), "unsupported "+type(n).__name__)
            if type(n) is ast.FunctionDef: require(n is f, "nested function")
            if type(n) is ast.arg: require(n.annotation is None, "no annotations")
            if type(n) is ast.Name: require(n.id in args|{'math','ValueError'}, "unknown name")
            if type(n) is ast.Attribute: require(ast.unparse(n)=="math.sqrt","only math.sqrt")
            if type(n) is ast.Call: require(ast.unparse(n.func) in ("math.sqrt","ValueError") and len(n.args)<=1 and not n.keywords, "invalid call")
            if type(n) is ast.Constant:
                if type(n.value) is str:
                    require(any(type(p) is ast.Call and ast.unparse(p.func)=="ValueError" and n in p.args for p in ast.walk(f)), "strings only in ValueError")
                else: require(type(n.value) in (int,float) and abs(n.value)<=1e9,"numeric limit")
    code="import math\n\n"+ast.unparse(tree)+"\n"
    env={"__builtins__":{}, "math":math, "ValueError":ValueError}
    exec(compile(tree, "<checked>", "exec"),env)
    cases=[("percent",100,20),("percent",-100,10),("percent",50,0),("sqrt",16),("sqrt",0),("sqrt",-1),("solve",2,4),("solve",-3,9),("solve",0,5),("solve",0,0)]
    try:
        for row in json.loads(extra)[:5]:
            if type(row) is list and row and type(row[0]) is str and len(row)=={"percent":3,"sqrt":2,"solve":3}.get(row[0]) and all(type(x) in (float,int) and abs(x)<=10000 and (x==0 or abs(x)>=1e-6) for x in row[1:]) and tuple(row) not in cases:
                cases.append(tuple(row))
    except (TypeError,ValueError,RecursionError): pass
    results=[]
    for name,*args in cases:
        try:
            expected={"percent":lambda a,b:a*b/100,"sqrt":math.sqrt,"solve":lambda a,b:-b/a}[name](*args)
        except (ValueError,ZeroDivisionError): expected="ValueError"
        try:
            value=env[name](*args)
            passed=type(value) in (float,int) and type(expected)!=str and math.isclose(value,expected,abs_tol=1e-10)
            value=str(value)[:50] if type(value) in (float,int) else "invalid return"
        except Exception as e:
            value=type(e).__name__
            passed=value==expected
        results.append(("OK " if passed else "FAIL ")+name+str(tuple(args))+" -> "+value+" expected "+str(expected))
    return ("PASS" if all(x.startswith("OK ") for x in results) else "FAIL")+"\n"+"\n".join(results)+"\n---SOURCE---\n"+code

def run(src,tests):
    try: print(check(src,tests))
    except Exception as e: print("REJECT "+type(e).__name__+" "+str(e)[:160])
