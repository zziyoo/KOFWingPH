"""Link the two live S0 helpers to their own controllers for the movement domain."""


def require(ok, reason):
    if not ok:
        raise ValueError(reason)


def _test(node, root=False):
    """Keep guard order and redirects. Do not collapse missing slots into parent writes."""
    kind, op, args = node["kind"], node["value"], node["args"]
    if kind == "redirect":
        require(not root and args[0]["value"] == "root", "unknown helper redirect")
        return _test(args[1], True)
    if kind == "number":
        return dict(op="number", n=int(op))
    if kind == "symbol" and op in ("power", "roundstate", "ishelper", "teamside"):
        return dict(op=op)
    if root and kind == "symbol" and op == "stateno":
        return dict(op="rootState")
    if root and kind == "legacy-animelem":
        # This test requires an earlier positive check for super state 900 or 950.
        return dict(op="outside")
    if kind == "call" and op in ("var", "numexplod"):
        require(len(args) == 1 and args[0]["kind"] == "number", "dynamic helper lookup")
        n = int(args[0]["value"])
        if op == "numexplod":
            require(not root, "foreign Explod")
            return dict(op=op, n=n)
        require(n in ((12, 13, 14, 59) if root else (59,)), "unknown helper slot")
        return dict(op="rootVar" if root else "localVar", n=n)
    if kind == "binary" and op == "=" and args[1]["kind"] == "string":
        lhs = args[0]
        if lhs["kind"] == "redirect":
            require(lhs["args"][0]["value"] == "root", "unknown command owner")
            root = True
            lhs = lhs["args"][1]
        require(lhs["kind"] == "symbol" and lhs["value"] == "command", "unknown helper command")
        return dict(op="rootCommand" if root else "command", name=args[1]["value"])
    if kind == "unary" and op in ("!", "-"):
        return dict(op=op, a=_test(args[0], root))
    if kind in ("group", "binary") and op in ("&&", "||", "=", "!=", ">=", "<"):
        return dict(op=op, a=_test(args[0], root), b=_test(args[1], root))
    raise ValueError(f"unsupported helper test {kind}/{op}")


def _row(c):
    fields = dict(c["entries"])
    op = c["type"]
    site = f"{c['file']}@{c['line']}"
    arg = 0
    if op == "assertspecial":
        require({fields["flag"].lower(), fields["flag2"].lower()} == {"invisible", "noshadow"}, site)
    elif op == "varset":
        arg = int(fields["var(59)"])
    elif op in ("explod", "removeexplod", "modifyexplod"):
        arg = int(fields["id"])
        if op == "explod":
            if arg in (4000, 4100, 4002, 4102):
                require(int(fields["anim"]) == arg and fields["bindtime"] == fields["removetime"] == "-1"
                        and "scale" not in fields, site)
            else:
                op = "outside"
        elif op == "modifyexplod" and arg in (4002, 4102):
            # In the zero-power motion domain only the zero-remainder arm is reachable.
            scale, = [v["ast"] for v in c["expressions"] if v["field"] == "scale"]
            x, y = scale["args"]
            cond, zero, _ = x["args"]
            rem, rhs = cond["args"]
            who, divisor = rem["args"]
            require(x["value"] == "ifelse" and y["value"] == "1" and cond["value"] == "="
                    and rem["value"] == "%" and divisor["value"] == "1000"
                    and [a["value"] for a in who["args"]] == ["root", "power"]
                    and zero["value"] == rhs["value"] == "0", site)
    elif op == "selfstate":
        op = "outside"  # Guarded by !IsHelper.
    else:
        require(op == "destroyself", site)
    return dict(site=site, guard=_test(c["condition"]), op=op, arg=arg)


def compile_helpers(z):
    states = {}
    for parent, helper, key in ((-2, 8000, 0), (5900, 20000, 1)):
        birth, = [dict(c["entries"]) for c in z.state(parent)["controllers"]
                  if c["type"] == "helper" and dict(c["entries"])["id"] == str(helper)]
        state = int(birth["stateno"])
        require(birth["helpertype"].lower() == "normal" and int(birth["keyctrl"]) == key
                and state == helper, "unlinked helper")
        body = z.state(state)
        fields = dict(body["entries"])
        air = int(fields["anim"])
        action = z.action(air)
        ticks, = [f["time"] for f in action["frames"]]
        require(body["file"] == "ST0" and fields["ctrl"] == "0" and action["loop_start"] is None
                and ticks in (-1, 1), "unsupported helper clock")
        states[helper] = dict(state=state, air=air, ticks=ticks, keyCtrl=bool(key),
                              rows=[_row(c) for c in body["controllers"]])
    return dict(states=states)
