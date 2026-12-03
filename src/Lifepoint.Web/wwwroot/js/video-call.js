// WebRTC for video visits. The VideoCall component owns the signalling (it relays offers, answers and ICE
// candidates through the server); this module owns the camera, the microphone and the peer connection.
// Media flows browser to browser. Only the doctor's side creates offers, so the two sides never collide.

export function createCall(dotnet, localVideo, remoteVideo, iceServers, isOfferer) {
    let localStream = null;
    let pc = null;
    let pendingCandidates = [];
    let closed = false;

    const report = (method, ...args) => {
        if (!closed) dotnet.invokeMethodAsync(method, ...args).catch(() => { /* circuit gone */ });
    };

    async function openMedia() {
        try {
            localStream = await navigator.mediaDevices.getUserMedia({ audio: true, video: { width: { ideal: 1280 }, height: { ideal: 720 } } });
            localVideo.srcObject = localStream;
            report("OnMediaReady", true, null);
        } catch (err) {
            // The call still works one way: the other side can be seen and heard.
            localStream = null;
            report("OnMediaReady", false, mediaErrorMessage(err));
        }
    }

    function newConnection() {
        closeConnection();
        // Candidates queued before this connection existed belong to it; stale ones from an older call fail harmlessly.
        pc = new RTCPeerConnection({ iceServers });

        if (localStream) {
            for (const track of localStream.getTracks()) pc.addTrack(track, localStream);
        } else {
            pc.addTransceiver("audio", { direction: "recvonly" });
            pc.addTransceiver("video", { direction: "recvonly" });
        }

        pc.ontrack = (event) => {
            if (remoteVideo.srcObject !== event.streams[0]) remoteVideo.srcObject = event.streams[0] ?? new MediaStream([event.track]);
        };
        pc.onicecandidate = (event) => {
            if (event.candidate) report("SendSignal", "ice", JSON.stringify(event.candidate));
        };
        pc.onconnectionstatechange = () => report("OnConnectionState", pc.connectionState);
        return pc;
    }

    function closeConnection() {
        if (pc) {
            pc.ontrack = pc.onicecandidate = pc.onconnectionstatechange = null;
            pc.close();
            pc = null;
        }
        remoteVideo.srcObject = null;
    }

    async function flushCandidates() {
        for (const candidate of pendingCandidates) await pc.addIceCandidate(candidate).catch(() => { });
        pendingCandidates = [];
    }

    const ready = openMedia();

    return {
        // The other side is in the room. The doctor's side starts a fresh connection with an offer.
        async peerJoined() {
            await ready;
            if (!isOfferer) return;
            const connection = newConnection();
            await connection.setLocalDescription(await connection.createOffer());
            report("SendSignal", "offer", JSON.stringify(connection.localDescription));
        },

        async receive(kind, payload) {
            await ready;
            const data = JSON.parse(payload);
            if (kind === "offer" && !isOfferer) {
                const connection = newConnection();
                await connection.setRemoteDescription(data);
                await flushCandidates();
                await connection.setLocalDescription(await connection.createAnswer());
                report("SendSignal", "answer", JSON.stringify(connection.localDescription));
            } else if (kind === "answer" && isOfferer && pc) {
                await pc.setRemoteDescription(data);
                await flushCandidates();
            } else if (kind === "ice") {
                if (pc && pc.remoteDescription) await pc.addIceCandidate(data).catch(() => { });
                else pendingCandidates.push(data);
            }
        },

        peerLeft() {
            closeConnection();
            pendingCandidates = [];
        },

        setMuted(muted) {
            localStream?.getAudioTracks().forEach((t) => { t.enabled = !muted; });
        },

        setCameraOff(off) {
            localStream?.getVideoTracks().forEach((t) => { t.enabled = !off; });
        },

        // Stops the camera and microphone too, so the browser's "in use" light goes off.
        dispose() {
            closed = true;
            closeConnection();
            localStream?.getTracks().forEach((t) => t.stop());
            localStream = null;
            localVideo.srcObject = null;
        },
    };
}

function mediaErrorMessage(err) {
    switch (err?.name) {
        case "NotAllowedError":
            return "Camera and microphone are blocked. Allow them in the browser's address bar, then reload the page.";
        case "NotFoundError":
            return "No camera or microphone was found. The other side can still be seen and heard.";
        case "NotReadableError":
            return "Another app is using the camera or microphone. Close it, then reload the page.";
        default:
            return window.isSecureContext
                ? "The camera and microphone couldn't be started."
                : "Video needs a secure (https) connection.";
    }
}
