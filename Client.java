import java.io.*;
import java.net.*;
import java.util.Scanner;

public class Client {
    public static void main(String[] args) {
        System.out.println("Connecting to Hospital Server...");
        try (Socket socket = new Socket("localhost", 9090);
             PrintWriter out = new PrintWriter(socket.getOutputStream(), true);
             BufferedReader in = new BufferedReader(new InputStreamReader(socket.getInputStream()));
             Scanner sc = new Scanner(System.in)) {

            while (true) {
                System.out.println("\n===================================");
                System.out.println("     LIFEPOINT HOSPITAL QUEUE");
                System.out.println("===================================");
                System.out.println("[1] Register as Patient");
                System.out.println("[2] View Current Queue");
                System.out.println("[3] Check Server Status (UDP)");
                System.out.println("[4] Get Daily Health Tip (HTTP)");
                System.out.println("[5] Exit");
                System.out.print("> ");
                
                String choice = sc.nextLine();
                if (choice.equals("1")) {
                    System.out.print("Enter name: "); String name = sc.nextLine();
                    System.out.print("Enter age: "); String age = sc.nextLine();
                    System.out.print("Enter complaint: "); String complaint = sc.nextLine();
                    
                    out.println("REGISTER:" + name + "|" + age + "|" + complaint);
                    String resp = in.readLine();
                    if (resp != null && resp.startsWith("SUCCESS")) {
                        System.out.println("\n[SERVER RESPONSE]: Registration successful!");
                        System.out.println("Your queue number is #" + resp.split(":")[1]);
                        System.out.println("Please wait for your turn.");
                    } else if (resp != null && resp.startsWith("ERROR")) {
                        System.err.println("\n[SERVER RESPONSE]: " + resp);
                    }
                } else if (choice.equals("2")) {
                    out.println("VIEW");
                    String line;
                    while ((line = in.readLine()) != null) {
                        if (line.equals("END_OF_LIST")) break;
                        System.out.println(line);
                    }
                } else if (choice.equals("3")) {
                    checkStatusUDP();
                } else if (choice.equals("4")) {
                    getHealthTipHTTP();
                } else if (choice.equals("5")) {
                    out.println("EXIT");
                    System.out.println("Exiting system. Goodbye!");
                    break;
                } else {
                    System.out.println("Invalid choice. Try again.");
                }
            }
        } catch (IOException e) {
            System.err.println("[CLIENT ERROR] Could not connect to server: " + e.getMessage());
            System.err.println("Make sure Server.java is running first.");
        }
    }

    // ==========================================
    // UDP IMPLEMENTATION (Requirement #3)
    // ==========================================
    private static void checkStatusUDP() {
        try (DatagramSocket socket = new DatagramSocket()) {
            socket.setSoTimeout(2000);
            byte[] buffer = "PING".getBytes();
            InetAddress address = InetAddress.getByName("localhost");
            DatagramPacket packet = new DatagramPacket(buffer, buffer.length, address, 9091);
            
            System.out.println("[UDP] Sending ping to server...");
            socket.send(packet);

            byte[] responseBuffer = new byte[256];
            DatagramPacket responsePacket = new DatagramPacket(responseBuffer, responseBuffer.length);
            socket.receive(responsePacket);
            
            String response = new String(responsePacket.getData(), 0, responsePacket.getLength());
            System.out.println("[UDP RESPONSE]: " + response);
        } catch (SocketTimeoutException e) {
            System.err.println("[UDP ERROR]: Server is not responding (Timed out).");
        } catch (IOException e) {
            System.err.println("[UDP ERROR]: " + e.getMessage());
        }
    }

    // ==========================================
    // HTTP IMPLEMENTATION (Requirement #3)
    // ==========================================
    private static void getHealthTipHTTP() {
        System.out.println("[HTTP] Fetching health advice...");
        try {
            // Using Advice Slip JSON API (Public)
            URL url = new URL("https://api.adviceslip.com/advice");
            HttpURLConnection conn = (HttpURLConnection) url.openConnection();
            conn.setRequestMethod("GET");

            try (BufferedReader reader = new BufferedReader(new InputStreamReader(conn.getInputStream()))) {
                String response = reader.readLine();
                // Simple parsing (since we avoid heavy JSON libraries for basic assignments)
                String advice = response.split("\"advice\":\"")[1].split("\"")[0];
                System.out.println("\n[HEALTH TIP]: " + advice);
            }
        } catch (Exception e) {
            System.err.println("[HTTP ERROR]: Could not fetch tip. " + e.getMessage());
        }
    }
}
