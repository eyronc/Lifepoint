import java.io.*;
import java.net.*;
import java.util.*;
import java.time.LocalDateTime;
import java.time.format.DateTimeFormatter;

// ==========================================
// OOP STRUCTURES
// ==========================================

abstract class Person {
    protected String name;
    protected int age;
    public Person(String name, int age) { this.name = name; this.age = age; }
    abstract String getRole();
    void displayInfo() {
        System.out.println("[" + getRole() + "] Name: " + name + ", Age: " + age);
    }
}

interface Queueable {
    void joinQueue(int number);
    int getQueueNumber();
}

class Patient extends Person implements Queueable {
    private String complaint;
    private int queueNumber;
    private String timestamp;

    public Patient(String name, int age, String complaint) {
        super(name, age);
        this.complaint = complaint;
    }

    @Override String getRole() { return "Patient"; }
    @Override public void joinQueue(int number) { this.queueNumber = number; }
    @Override public int getQueueNumber() { return queueNumber; }

    public String getComplaint() { return complaint; }
    public void setTimestamp(String ts) { this.timestamp = ts; }

    @Override
    public String toString() {
        return queueNumber + " | " + name + " | " + age + " | " + complaint + " | " + timestamp;
    }
}

class Doctor extends Person {
    private String specialization;
    public Doctor(String name, int age, String specialization) {
        super(name, age);
        this.specialization = specialization;
    }
    @Override String getRole() { return "Doctor (" + specialization + ")"; }

    @Override
    void displayInfo() {
        super.displayInfo();
        System.out.println("Specialization: " + specialization);
    }
}

// ==========================================
// SERVER LOGIC
// ==========================================

class QueueManager {
    private static final String FILE_PATH = "patients.txt";
    private List<Patient> queue = Collections.synchronizedList(new LinkedList<>());
    private int lastNumber = 0;

    public QueueManager() { loadRecords(); }

    public synchronized int register(String name, int age, String complaint) {
        Patient p = new Patient(name, age, complaint);
        p.joinQueue(++lastNumber);
        p.setTimestamp(LocalDateTime.now().format(DateTimeFormatter.ofPattern("yyyy-MM-dd HH:mm:ss")));
        queue.add(p);
        saveToFile(p);
        return p.getQueueNumber();
    }

    public synchronized String getQueueList() {
        if (queue.isEmpty()) return "\n[!] Queue is currently empty.";
        StringBuilder sb = new StringBuilder("\n+-----+----------------------+-----+---------------------------+\n");
        sb.append(String.format("| %-3s | %-20s | %-3s | %-25s |\n", "NO", "NAME", "AGE", "COMPLAINT"));
        sb.append("+-----+----------------------+-----+---------------------------+\n");
        for (Patient p : queue) {
            String[] parts = p.toString().split(" \\| ");
            sb.append(String.format("| %-3s | %-20s | %-3s | %-25s |\n", 
                parts[0], parts[1], parts[2], parts[3]));
        }
        sb.append("+-----+----------------------+-----+---------------------------+\n");
        sb.append("END_OF_LIST");
        return sb.toString();
    }

    private void saveToFile(Patient p) {
        try (FileWriter fw = new FileWriter(FILE_PATH, true);
             BufferedWriter bw = new BufferedWriter(fw);
             PrintWriter out = new PrintWriter(bw)) {
            out.println(p.toString());
        } catch (IOException e) {
            System.err.println("[ERROR] IO Failure: " + e.getMessage());
        }
    }

    private void loadRecords() {
        File file = new File(FILE_PATH);
        if (!file.exists()) return;
        try (BufferedReader br = new BufferedReader(new FileReader(file))) {
            String line;
            while ((line = br.readLine()) != null) {
                String[] parts = line.split(" \\| ");
                if (parts.length >= 5) {
                    try {
                        int num = Integer.parseInt(parts[0].trim());
                        String name = parts[1].trim();
                        int age = Integer.parseInt(parts[2].trim());
                        String complaint = parts[3].trim();
                        String ts = parts[4].trim();

                        Patient p = new Patient(name, age, complaint);
                        p.joinQueue(num);
                        p.setTimestamp(ts);
                        queue.add(p);

                        if (num > lastNumber) lastNumber = num;
                    } catch (NumberFormatException e) {
                        if (!line.trim().isEmpty()) {
                            System.err.println("[DEBUG] Skipping malformed record: " + line);
                        }
                    }
                }
            }
            System.out.println("[SERVER] Records loaded. Count: " + queue.size() + ", Last ID: " + lastNumber);
        } catch (IOException e) {
            System.err.println("[ERROR] Load Failure: " + e.getMessage());
        }
    }
}

class ClientHandler implements Runnable {
    private Socket socket;
    private QueueManager qm;

    public ClientHandler(Socket s, QueueManager qm) { this.socket = s; this.qm = qm; }

    @Override
    public void run() {                                          // ← only ONE run() here
        try (BufferedReader in = new BufferedReader(new InputStreamReader(socket.getInputStream()));
             PrintWriter out = new PrintWriter(socket.getOutputStream(), true)) {

            String request;
            while ((request = in.readLine()) != null) {
                if (request.startsWith("REGISTER:")) {          // ← matched "REGISTER:" consistently
                    try {
                        String[] d = request.substring(9).split("\\|");
                        int qNo = qm.register(d[0], Integer.parseInt(d[1].trim()), d[2]);
                        out.println("SUCCESS:" + qNo);
                    } catch (Exception e) {
                        out.println("ERROR:Invalid registration data.");
                    }
                } else if (request.equals("VIEW")) {
                    out.println(qm.getQueueList());
                } else if (request.equals("EXIT")) {
                    break;
                }
            }
        } catch (IOException e) {
            System.err.println("[SERVER] Connection lost with a client.");
        } finally {
            try { socket.close(); } catch (IOException e) {}
        }
    }                                                            // ← closing brace for run()
}                                                                // ← closing brace for ClientHandler

// // ==========================================
// // UDP STATUS SERVER
// // ==========================================

class UDPServer implements Runnable {
    @Override
    public void run() {
        try (DatagramSocket socket = new DatagramSocket(9091)) {
            byte[] buffer = new byte[256];
            while (true) {
                DatagramPacket packet = new DatagramPacket(buffer, buffer.length);
                socket.receive(packet);
                String message = new String(packet.getData(), 0, packet.getLength());
                if (message.equals("PING")) {
                    byte[] response = "LIFEPOINT_SERVER_ALIVE".getBytes();
                    DatagramPacket reply = new DatagramPacket(
                        response, response.length, packet.getAddress(), packet.getPort()
                    );
                    socket.send(reply);
                }
            }
        } catch (IOException e) {
            System.err.println("[UDP ERROR] " + e.getMessage());
        }
    }
}

public class Server {
    public static void main(String[] args) {
        System.out.println("+---------------------------------------+");
        System.out.println("|      LIFEPOINT HOSPITAL SERVER        |");
        System.out.println("+---------------------------------------+");
        
        QueueManager qm = new QueueManager();

        new Thread(new UDPServer()).start();
        System.out.println("[UDP] Service active on port 9091");

        try (ServerSocket serverSocket = new ServerSocket(9090)) {
            System.out.println("[TCP] Service active on port 9090");
            System.out.println(">>> Waiting for patients...\n");
            while (true) {
                Socket client = serverSocket.accept();
                System.out.println("[TCP] Connection from " + client.getInetAddress());
                new Thread(new ClientHandler(client, qm)).start();
            }
        } catch (IOException e) {
            System.err.println("[SERVER FATAL] " + e.getMessage());
        }
    }
}