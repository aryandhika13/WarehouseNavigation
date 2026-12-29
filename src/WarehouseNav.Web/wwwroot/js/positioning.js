window.warehousePositioning = (() => {
    let qrScanner = null;
    let wedgeHandler = null;
    let wedgeBuffer = "";
    let lastKeyTime = 0;

    return {
        startQrCamera: async (elementId, dotNetRef) => {
            if (typeof Html5Qrcode === "undefined") {
                throw new Error("Library html5-qrcode belum termuat.");
            }
            if (qrScanner) {
                await window.warehousePositioning.stopQrCamera();
            }
            qrScanner = new Html5Qrcode(elementId);
            await qrScanner.start(
                { facingMode: "environment" },
                { fps: 8, qrbox: { width: 220, height: 220 } },
                (decodedText) => {
                    dotNetRef.invokeMethodAsync("HandleQrDecoded", decodedText);
                },
                () => { /* abaikan frame tanpa QR */ }
            );
        },

        stopQrCamera: async () => {
            if (!qrScanner) return;
            try {
                if (qrScanner.isScanning) {
                    await qrScanner.stop();
                }
                qrScanner.clear();
            } catch { /* abaikan */ }
            qrScanner = null;
        },

        startKeyboardWedge: (dotNetRef) => {
            if (wedgeHandler) return;

            wedgeHandler = (e) => {
                // Jangan ganggu user yang sedang mengetik normal di input/textarea/select
                const tag = (e.target && e.target.tagName) ? e.target.tagName.toUpperCase() : "";
                const now = Date.now();
                const delta = now - lastKeyTime;
                lastKeyTime = now;

                if (e.key === "Enter") {
                    if (wedgeBuffer.length >= 4) {
                        const code = wedgeBuffer;
                        wedgeBuffer = "";
                        if (tag === "INPUT" || tag === "TEXTAREA") {
                            e.preventDefault();
                        }
                        dotNetRef.invokeMethodAsync("HandleWedgeScan", code);
                    } else {
                        wedgeBuffer = "";
                    }
                    return;
                }

                // Hardware barcode scanner mengetik sangat cepat (< 60ms per karakter)
                if (e.key.length === 1) {
                    if (delta > 80) {
                        wedgeBuffer = "";
                    }
                    if (tag !== "INPUT" && tag !== "TEXTAREA" && tag !== "SELECT") {
                        wedgeBuffer += e.key;
                    } else if (delta <= 60) {
                        wedgeBuffer += e.key;
                    }
                }
            };

            window.addEventListener("keydown", wedgeHandler, true);
        },

        stopKeyboardWedge: () => {
            if (!wedgeHandler) return;
            window.removeEventListener("keydown", wedgeHandler, true);
            wedgeHandler = null;
            wedgeBuffer = "";
        }
    };
})();