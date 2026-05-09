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
        if (queue.isEmpty()) return "Queue is currently empty.";
        StringBuilder sb = new StringBuilder("\n--- CURRENT QUEUE ---\n");
        for (Patient p : queue) sb.append(p.toString()).append("\n");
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
                if (parts.length >= 1) {
                    try {
                        int num = Integer.parseInt(parts[0].trim());
                        if (num > lastNumber) lastNumber = num;
                    } catch (NumberFormatException e) {
                        // Skip header or invalid lines
                    }
                }
            }
            System.out.println("[SERVER] Records loaded. Last Queue ID: " + lastNumber);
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
    public void run() {
        try (BufferedReader in = new BufferedReader(new InputStreamReader(socket.getInputStream()));
             PrintWriter out = new PrintWriter(socket.getOutputStream(), true)) {
            
            String request;
            while ((request = in.readLine()) != null) {
                if (request.startsWith("REGISTER")) {
                    String[] d = request.substring(9).split("\\|");
                    int qNo = qm.register(d[0], Integer.parseInt(d[1]), d[2]);
                    out.println("SUCCESS:" + qNo);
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
    }
}

public class Server {
    public static void main(String[] args) {
        QueueManager qm = new QueueManager();
        try (ServerSocket serverSocket = new ServerSocket(9090)) {
            System.out.println("[SERVER] Lifepoint Hospital Server started on port 9090");
            while (true) {
                Socket client = serverSocket.accept();
                System.out.println("[SERVER] Client connected: " + client.getInetAddress());
                new Thread(new ClientHandler(client, qm)).start();
            }
        } catch (IOException e) {
            System.err.println("[SERVER FATAL] " + e.getMessage());
        }
    }
}
