import { StatusBar } from "expo-status-bar";
import { StyleSheet, Text, View } from "react-native";

// TODO: add content
export default function App() {
  return (
    <View style={styles.container}>
      <Text style={styles.title} accessibilityRole="header">
        AREA
      </Text>
      <Text style={styles.subtitle}>WIP...</Text>
      <StatusBar style="auto" />
    </View>
  );
}

const styles = StyleSheet.create({
  container: {
    flex: 1,
    backgroundColor: "#fff",
    alignItems: "center",
    justifyContent: "center",
  },
  title: {
    fontSize: 48,
    fontWeight: "bold",
    color: "#111",
  },
  subtitle: {
    marginTop: 8,
    fontSize: 18,
    color: "#555",
  },
});
