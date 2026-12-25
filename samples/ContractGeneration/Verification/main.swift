import Foundation
import NativeChannelsNative

private struct Currency: CurrencyHost {
    func onGetSymbol(_ input: String) throws -> String {
        precondition(input == "EUR")
        return "€"
    }
}

private final class Response: NSObject, Reply {
    let done = DispatchSemaphore(value: 0)

    func complete(_ status: Int32, payload: Data) {
        precondition(status == 0)
        let value = try? JsonMethodCodec.result(payload) as? String
        precondition(value == "€")
        done.signal()
    }
}

let bridge = NativeBridge()
defer { bridge.close() }
precondition(Currency().install(bridge))
private let response = Response()
let payload = try JsonMethodCodec.encodeCall("getSymbol", arguments: "EUR")
bridge.sendRequest(UUID().uuidString, channel: "plugin.maui.currency", payload: payload, reply: response)
precondition(response.done.wait(timeout: .now() + 5) == .success)
print("PASS Swift currency host")
