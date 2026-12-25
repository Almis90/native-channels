package dev.nativechannels.contractsample

import dev.nativechannels.JsonMethodCodec
import dev.nativechannels.NativeBridge
import java.util.UUID
import java.util.concurrent.CompletableFuture
import java.util.concurrent.TimeUnit

private object Currency : CurrencyHost {
    override fun onGetSymbol(input: String): String {
        require(input == "EUR")
        return "€"
    }
}

fun main() {
    NativeBridge().use { bridge ->
        Currency.install(bridge)
        val response = CompletableFuture<ByteArray>()
        val payload = JsonMethodCodec.encodeCall("getSymbol", "EUR")
        bridge.sendRequest(UUID.randomUUID().toString(), "plugin.maui.currency", payload) {
            status,
            bytes ->
            if (status == 0) response.complete(bytes)
            else response.completeExceptionally(IllegalStateException("Transport status: $status"))
        }
        check(JsonMethodCodec.result(response.get(5, TimeUnit.SECONDS)) == "€")
        println("PASS Kotlin currency host")
    }
}
