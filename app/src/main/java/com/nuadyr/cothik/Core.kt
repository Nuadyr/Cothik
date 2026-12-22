package com.nuadyr.cothik
import com.sun.jna.Native
import com.sun.jna.Pointer
import org.json.JSONArray
import org.json.JSONObject

private object Lib {
    init { Native.register("cothik") }
    external fun cothik_call(request: ByteArray): Pointer
    external fun cothik_free(p: Pointer)
}
fun JSONArray.strings() = List(length()) { getString(it) }
fun JSONArray.objects() = List(length()) { getJSONObject(it) }

class Core(private val dir: String) {
    fun call(op: String, args: Map<String, Any> = emptyMap()): JSONObject {
        val request = JSONObject().put("op", op).put("dir", dir)
        args.forEach { (k, v) -> request.put(k, if (v is List<*>) JSONArray(v) else v) }
        val p = Lib.cothik_call((request.toString() + '\u0000').toByteArray())
        val reply = JSONObject(p.getString(0, "UTF-8"))
        Lib.cothik_free(p)
        check(!reply.has("error")) { reply.getString("error") }
        return reply
    }
}
