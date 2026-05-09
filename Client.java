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
                System.out.println("[3] Exit");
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
                    }
                } else if (choice.equals("2")) {
                    out.println("VIEW");
                    String line = in.readLine();
                    if (line != null) {
                        System.out.println(line);
                        while (in.ready()) {
                            System.out.println(in.readLine());
                        }
                    }
                } else if (choice.equals("3")) {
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
}
